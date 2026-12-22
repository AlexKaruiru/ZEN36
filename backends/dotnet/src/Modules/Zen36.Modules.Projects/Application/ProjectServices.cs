using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Projects.Contracts;
using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Projects.Application;

/// <summary>Projects, tasks, team, milestones, time, costs and billing through AR.</summary>
public sealed class ProjectService(IProjectRepository store, IProjectUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock, IReceivablesService receivables) : IProjectCosting
{
    public const string ApprovePermission = "prj.time.approve";

    private string Me => currentUser.UserName ?? string.Empty;

    private static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>The project if it exists and its branch is in the user's scope.</summary>
    internal async Task<Project?> FindAsync(string? code, CancellationToken ct) =>
        (await store.ListAsync<Project>(p => p.Code == Norm(code), ct)).FirstOrDefault() is { } p && currentUser.CanSeeOrgUnit(p.Branch) ? p : null;

    private async Task<Result<Project>> ProjectAsync(string? code, CancellationToken ct) =>
        await FindAsync(code, ct) is { } p ? p : PrjErrors.NotFound("Project", Norm(code));

    private bool Manages(Project p) => currentUser.HasPermission(ApprovePermission) || string.Equals(p.Manager, Me, StringComparison.OrdinalIgnoreCase);

    // ---- projects ----

    public async Task<Result<ProjectDto>> CreateAsync(CreateProjectRequest r, CancellationToken ct)
    {
        var created = Project.Create(r.Code, r.Name, r.Manager, r.Billing, r.StartDate, r.EndDate, r.CustomerCode, r.ContractValue, r.IncomeAccountCode, r.TaxCode, r.Branch);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await CustomerCheckAsync(created.Value.CustomerCode, ct) is { } bad)
        {
            return bad;
        }

        store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(ct) ? await DtoAsync(created.Value, ct) : PrjErrors.Exists("Project", created.Value.Code);
    }

    public async Task<Result<ProjectDto>> UpdateAsync(string code, UpdateProjectRequest r, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        if (p.Status == ProjectStatus.Closed)
        {
            return PrjErrors.NotActive(p.Code);
        }

        var invoiced = (await store.ListAsync<ProjectInvoice>(i => i.ProjectId == p.Id, ct)).Count > 0;
        if (invoiced && (r.Billing != p.Billing || Norm(r.CustomerCode) != (p.CustomerCode ?? string.Empty)))
        {
            return PrjErrors.Rule("invoiced", $"Project {p.Code} has invoices: its billing method and customer stay.");
        }

        var set = p.Update(r.Name, r.Manager, r.Billing, r.StartDate, r.EndDate, r.CustomerCode, r.ContractValue, r.IncomeAccountCode, r.TaxCode, r.Branch);
        if (set.IsFailure)
        {
            return set.Error;
        }

        if (await CustomerCheckAsync(p.CustomerCode, ct) is { } bad)
        {
            return bad;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await DtoAsync(p, ct);
    }

    public async Task<Result<ProjectDto>> SetStatusAsync(string code, ProjectStatus status, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        if (status is ProjectStatus.Completed or ProjectStatus.Closed)
        {
            var open = await store.ListAsync<TimeEntry>(t => t.ProjectId == p.Id && (t.Status == TimeStatus.Draft || t.Status == TimeStatus.Submitted), ct);
            if (open.Count > 0)
            {
                return PrjErrors.Rule("pending_time", $"{open.Count} time entries are not approved or rejected yet.");
            }
        }

        if (status == ProjectStatus.Closed && (await UnbilledAsync(p, null, ct)).Total > 0)
        {
            return PrjErrors.Rule("unbilled", $"Project {p.Code} has unbilled time or costs: bill them first.");
        }

        var set = p.SetStatus(status);
        if (set.IsFailure)
        {
            return set.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await DtoAsync(p, ct);
    }

    public async Task<IReadOnlyList<ProjectSummaryDto>> ListAsync(ProjectStatus? status, string? manager, CancellationToken ct) =>
        [.. (await store.ListAsync<Project>(p => status == null || p.Status == status, ct))
            .Where(p => currentUser.CanSeeOrgUnit(p.Branch) && (manager is null || string.Equals(p.Manager, manager.Trim(), StringComparison.OrdinalIgnoreCase)))
            .OrderBy(p => p.Code).Select(p => new ProjectSummaryDto(p.Code, p.Name, p.Manager, p.CustomerCode, p.Billing, p.Status))];

    public async Task<Result<ProjectDto>> GetAsync(string code, CancellationToken ct) =>
        await ProjectAsync(code, ct) is { IsSuccess: true, Value: var p } ? await DtoAsync(p, ct) : PrjErrors.NotFound("Project", Norm(code));

    public Task<Result<ProjectDto>> AddTaskAsync(string code, TaskRequest r, CancellationToken ct) =>
        ChangeAsync(code, p => p.AddTask(r.Code, r.Name, r.BudgetHours, r.BudgetCost), ct);

    public Task<Result<ProjectDto>> UpdateTaskAsync(string code, string task, UpdateTaskRequest r, CancellationToken ct) =>
        ChangeAsync(code, p => p.Task(task) is { } t ? t.Update(r.Name, r.BudgetHours, r.BudgetCost, r.Closed) : PrjErrors.NotFound("Task", Norm(task)), ct);

    public Task<Result<ProjectDto>> SetMemberAsync(string code, MemberRequest r, CancellationToken ct) =>
        ChangeAsync(code, p => p.SetMember(r.UserName, r.Role, r.CostRate, r.BillRate), ct);

    public Task<Result<ProjectDto>> AddMilestoneAsync(string code, MilestoneRequest r, CancellationToken ct) =>
        ChangeAsync(code, p => p.AddMilestone(r.Name, r.DueDate, r.Amount), ct);

    public Task<Result<ProjectDto>> ReachMilestoneAsync(string code, Guid milestoneId, CancellationToken ct) =>
        ChangeAsync(code, p => p.Milestones.FirstOrDefault(m => m.Id == milestoneId) is { } m ? m.Reach(clock.Today) : PrjErrors.NotFound("Milestone", milestoneId.ToString()), ct);

    private async Task<Result<ProjectDto>> ChangeAsync<T>(string code, Func<Project, Result<T>> change, CancellationToken ct) =>
        await ChangeAsync(code, p => change(p) is { IsFailure: true } r ? Result.Failure(r.Error) : Result.Success(), ct);

    private async Task<Result<ProjectDto>> ChangeAsync(string code, Func<Project, Result> change, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        if (p.Status == ProjectStatus.Closed)
        {
            return PrjErrors.NotActive(p.Code);
        }

        var done = change(p);
        if (done.IsFailure)
        {
            return done.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await DtoAsync(p, ct);
    }

    private async Task<Error?> CustomerCheckAsync(string? customerCode, CancellationToken ct) =>
        customerCode is null ? null
        : await receivables.GetCustomerAsync(customerCode, ct) is { IsActive: true } ? null
        : PrjErrors.NotFound("Customer", customerCode);

    // ---- time ----

    public async Task<Result<TimeEntryDto>> LogTimeAsync(LogTimeRequest r, CancellationToken ct)
    {
        var found = await ProjectAsync(r.ProjectCode, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        var person = PrjErrors.Opt(r.Person) ?? Me;
        if (!string.Equals(person, Me, StringComparison.OrdinalIgnoreCase) && !Manages(p))
        {
            return Error.Forbidden("prj.not_allowed", "Only the project manager or an approver logs time for someone else.");
        }

        if (WorkCheck(p, r.TaskCode, out var task) is { } bad)
        {
            return bad;
        }

        if (p.Member(person) is not { } member)
        {
            return PrjErrors.Rule("not_member", $"{person} is not on the team of project {p.Code}.");
        }

        if (r.Date > clock.Today || r.Date < p.StartDate)
        {
            return PrjErrors.Invalid("Time is logged from the project start up to today.");
        }

        var created = TimeEntry.Create(p, task!, member, r.Date, r.Hours, r.Description, r.Billable);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var day = (await store.ListAsync<TimeEntry>(t => t.Person == member.UserName && t.WorkDate == r.Date && t.Status != TimeStatus.Rejected, ct)).Sum(t => t.Hours);
        if (day + r.Hours > 24)
        {
            return PrjErrors.Rule("day_full", $"{member.UserName} already has {day} hours on {r.Date:yyyy-MM-dd}.");
        }

        store.Add(created.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return Dto(created.Value, p);
    }

    public async Task<IReadOnlyList<TimeEntryDto>> TimeAsync(string? projectCode, string? person, TimeStatus? status, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var projects = (await store.ListAsync<Project>(null, ct)).Where(p => currentUser.CanSeeOrgUnit(p.Branch) && (projectCode is null || p.Code == Norm(projectCode)))
            .ToDictionary(p => p.Id);
        var who = PrjErrors.Opt(person);
        var rows = await store.ListAsync<TimeEntry>(t => t.WorkDate >= from && t.WorkDate <= to && (status == null || t.Status == status), ct);
        return [.. rows.Where(t => projects.ContainsKey(t.ProjectId) && (who is null || string.Equals(t.Person, who, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(t => t.WorkDate).ThenBy(t => t.Person).Select(t => Dto(t, projects[t.ProjectId]))];
    }

    public Task<Result<TimeEntryDto>> SubmitTimeAsync(Guid id, CancellationToken ct) =>
        TimeChangeAsync(id, (p, t) => string.Equals(t.Person, Me, StringComparison.OrdinalIgnoreCase) || Manages(p)
            ? t.Submit() : Error.Forbidden("prj.not_allowed", "Only the person or the project manager submits time."), ct);

    public Task<Result<TimeEntryDto>> ApproveTimeAsync(Guid id, CancellationToken ct) =>
        TimeChangeAsync(id, (p, t) => Manages(p) ? t.Approve(Me) : Error.Forbidden("prj.not_allowed", "Only the project manager or an approver approves time."), ct);

    public Task<Result<TimeEntryDto>> RejectTimeAsync(Guid id, RejectTimeRequest r, CancellationToken ct) =>
        TimeChangeAsync(id, (p, t) => Manages(p) ? t.Reject(Me, r.Reason) : Error.Forbidden("prj.not_allowed", "Only the project manager or an approver rejects time."), ct);

    /// <summary>A draft or rejected entry of the user's own (or any, for the manager) is deleted.</summary>
    public async Task<Result> DeleteTimeAsync(Guid id, CancellationToken ct)
    {
        var found = await TimeEntryAsync(id, ct);
        if (found.IsFailure)
        {
            return Result.Failure(found.Error);
        }

        var (p, t) = found.Value;

        if (!t.CanEdit || !(string.Equals(t.Person, Me, StringComparison.OrdinalIgnoreCase) || Manages(p)))
        {
            return PrjErrors.Rule("time_state", "Only your own draft or rejected time is deleted.");
        }

        store.Remove(t);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result<TimeEntryDto>> TimeChangeAsync(Guid id, Func<Project, TimeEntry, Result> change, CancellationToken ct)
    {
        var found = await TimeEntryAsync(id, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (p, t) = found.Value;

        var done = change(p, t);
        if (done.IsFailure)
        {
            return done.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(t, p);
    }

    private async Task<Result<(Project, TimeEntry)>> TimeEntryAsync(Guid id, CancellationToken ct)
    {
        if ((await store.ListAsync<TimeEntry>(t => t.Id == id, ct)).FirstOrDefault() is { } t
            && (await store.ListAsync<Project>(p => p.Id == t.ProjectId, ct)).FirstOrDefault() is { } p && currentUser.CanSeeOrgUnit(p.Branch))
        {
            return (p, t);
        }

        return PrjErrors.NotFound("Time entry", id.ToString());
    }

    // ---- costs ----

    public async Task<Result<ProjectCostDto>> AddCostAsync(string code, CostRequest r, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        if (WorkCheck(p, r.TaskCode, out var task) is { } bad)
        {
            return bad;
        }

        var created = ProjectCost.Create(p, task!, r.Date, r.Type, r.Description, r.Amount, r.Billable, r.MarkupPercent, CostSource.Manual, null);
        if (created.IsFailure)
        {
            return created.Error;
        }

        store.Add(created.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return Dto(created.Value, p);
    }

    public async Task<Result<IReadOnlyList<ProjectCostDto>>> CostsAsync(string code, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        return (await store.ListAsync<ProjectCost>(c => c.ProjectId == p.Id, ct)).OrderBy(c => c.CostDate).Select(c => Dto(c, p)).ToList();
    }

    /// <summary>A manual cost not yet invoiced is removed (costs sent by other modules are reversed by them with a negative cost).</summary>
    public async Task<Result> DeleteCostAsync(string code, Guid id, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return Result.Failure(found.Error);
        }

        var p = found.Value;

        if ((await store.ListAsync<ProjectCost>(c => c.Id == id && c.ProjectId == p.Id, ct)).FirstOrDefault() is not { } cost)
        {
            return PrjErrors.NotFound("Cost", id.ToString());
        }

        if (cost.Source != CostSource.Manual || cost.InvoiceNumber is not null || p.Status == ProjectStatus.Closed)
        {
            return PrjErrors.Rule("cost_locked", "Only a manual cost not yet invoiced, on a project not closed, is deleted.");
        }

        store.Remove(cost);
        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    async Task<Result> IProjectCosting.RecordCostAsync(ProjectCostCommand c, CancellationToken ct)
    {
        if (!Enum.TryParse<CostType>(c.Type, true, out var type) || !Enum.TryParse<CostSource>(c.Source, true, out var source) || source == CostSource.Manual
            || PrjErrors.Opt(c.SourceKey) is null)
        {
            return PrjErrors.Invalid("Type, a non-manual source and a source key are required.");
        }

        var key = c.SourceKey.Trim();
        if ((await store.ListAsync<ProjectCost>(x => x.SourceKey == key, ct)).Count > 0)
        {
            return Result.Success();
        }

        if ((await store.ListAsync<Project>(p => p.Code == Norm(c.ProjectCode), ct)).FirstOrDefault() is not { } p)
        {
            return PrjErrors.NotFound("Project", Norm(c.ProjectCode));
        }

        if (WorkCheck(p, c.TaskCode, out var task) is { } bad)
        {
            return bad;
        }

        var created = ProjectCost.Create(p, task!, c.Date, type, c.Description, c.Amount, c.Billable, 0, source, key);
        if (created.IsFailure)
        {
            return Result.Failure(created.Error);
        }

        store.Add(created.Value);
        await unitOfWork.TrySaveChangesAsync(ct); // false = a racing duplicate already recorded it
        return Result.Success();
    }

    private static Error? WorkCheck(Project p, string taskCode, out ProjectTask? task)
    {
        task = p.Task(taskCode);
        return !p.IsActive ? PrjErrors.NotActive(p.Code)
            : task is null ? PrjErrors.NotFound("Task", Norm(taskCode))
            : task.IsClosed ? PrjErrors.Rule("task_closed", $"Task {task.Code} is closed.")
            : null;
    }

    // ---- billing ----

    /// <summary>
    /// Invoices approved billable time (one line per person and rate) and billable costs (one line per type) dated up to UpTo
    /// on a time-and-materials project. Safe to retry: the AR invoice is found by its reference.
    /// </summary>
    public async Task<Result<ProjectInvoiceDto>> BillAsync(string code, BillProjectRequest r, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        if (p.Billing != BillingMethod.TimeAndMaterials || p.Status == ProjectStatus.Closed)
        {
            return PrjErrors.Rule("not_billable", $"Project {p.Code} is not an open time-and-materials project.");
        }

        var upTo = r.UpTo ?? clock.Today;
        var (time, costs, total) = await UnbilledAsync(p, upTo, ct);
        if (total <= 0)
        {
            return PrjErrors.Rule("nothing_to_bill", $"Project {p.Code} has nothing approved to bill up to {upTo:yyyy-MM-dd}.");
        }

        var lines = time.GroupBy(t => (t.Person, t.BillRate)).OrderBy(g => g.Key.Person)
            .Select(g => new ArInvoiceLineInput($"{p.Code} time: {g.Key.Person}", p.IncomeAccountCode!, g.Sum(t => t.Hours), g.Key.BillRate, p.TaxCode))
            .Concat(costs.GroupBy(c => c.Type).OrderBy(g => g.Key)
                .Select(g => new ArInvoiceLineInput($"{p.Code} {g.Key.ToString().ToLowerInvariant()} costs", p.IncomeAccountCode!, 1, g.Sum(c => c.BillAmount), p.TaxCode)))
            .ToList();
        var invoice = await InvoiceAsync(p, ProjectInvoiceKind.TimeAndMaterials, $"{p.Name}: time and costs up to {upTo:yyyy-MM-dd}", lines, total, upTo, ct);
        if (invoice.IsFailure)
        {
            return invoice.Error;
        }

        foreach (var t in time)
        {
            t.Invoiced(invoice.Value.InvoiceNumber);
        }

        foreach (var c in costs)
        {
            c.Invoiced(invoice.Value.InvoiceNumber);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(invoice.Value);
    }

    public async Task<Result<ProjectInvoiceDto>> InvoiceMilestoneAsync(string code, Guid milestoneId, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        if (p.Milestones.FirstOrDefault(m => m.Id == milestoneId) is not { } m)
        {
            return PrjErrors.NotFound("Milestone", milestoneId.ToString());
        }

        if (m.Status != MilestoneStatus.Reached || p.Status == ProjectStatus.Closed)
        {
            return PrjErrors.Rule("milestone_state", $"Milestone {m.Sequence} is {m.Status}: only a reached milestone is invoiced.");
        }

        var invoice = await InvoiceAsync(p, ProjectInvoiceKind.Milestone, $"{p.Name}: milestone {m.Sequence} {m.Name}",
            [new($"{p.Code} milestone {m.Sequence}: {m.Name}", p.IncomeAccountCode!, 1, m.Amount, p.TaxCode)], m.Amount, null, ct);
        if (invoice.IsFailure)
        {
            return invoice.Error;
        }

        m.Invoiced(invoice.Value.InvoiceNumber);
        await unitOfWork.SaveChangesAsync(ct);
        return Dto(invoice.Value);
    }

    public async Task<Result<IReadOnlyList<ProjectInvoiceDto>>> InvoicesAsync(string code, CancellationToken ct)
    {
        var found = await ProjectAsync(code, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var p = found.Value;

        return (await store.ListAsync<ProjectInvoice>(i => i.ProjectId == p.Id, ct)).OrderBy(i => i.Sequence).Select(Dto).ToList();
    }

    private async Task<Result<ProjectInvoice>> InvoiceAsync(Project p, ProjectInvoiceKind kind, string description, IReadOnlyList<ArInvoiceLineInput> lines, decimal amount,
        DateOnly? upTo, CancellationToken ct)
    {
        var sequence = (await store.ListAsync<ProjectInvoice>(i => i.ProjectId == p.Id, ct)).Select(i => i.Sequence).DefaultIfEmpty().Max() + 1;
        var reference = $"PRJ-{p.Code}-{sequence}";
        string number;
        if (await receivables.FindInvoiceAsync(p.CustomerCode!, reference, ct) is { } existing)
        {
            number = existing.Number;
        }
        else
        {
            var created = await receivables.CreateInvoiceAsync(new(p.CustomerCode!, clock.Today, reference, description, lines, "prj"), ct);
            if (created.IsFailure)
            {
                return created.Error;
            }

            number = created.Value.Number;
        }

        var invoice = new ProjectInvoice(p.Id, sequence, reference, kind, number, amount, clock.Today, upTo);
        store.Add(invoice);
        return invoice;
    }

    /// <summary>Approved billable time and billable costs not invoiced yet, dated up to upTo (all when null).</summary>
    internal async Task<(List<TimeEntry> Time, List<ProjectCost> Costs, decimal Total)> UnbilledAsync(Project p, DateOnly? upTo, CancellationToken ct)
    {
        var time = await store.ListAsync<TimeEntry>(t => t.ProjectId == p.Id && t.Billable && t.Status == TimeStatus.Approved && t.InvoiceNumber == null
            && (upTo == null || t.WorkDate <= upTo), ct);
        var costs = await store.ListAsync<ProjectCost>(c => c.ProjectId == p.Id && c.Billable && c.InvoiceNumber == null && (upTo == null || c.CostDate <= upTo), ct);
        return (time, costs, time.Sum(t => t.Value) + costs.Sum(c => c.BillAmount));
    }

    // ---- dtos ----

    internal async Task<ProjectDto> DtoAsync(Project p, CancellationToken ct)
    {
        var time = (await store.ListAsync<TimeEntry>(t => t.ProjectId == p.Id && t.Status == TimeStatus.Approved, ct)).ToList();
        var costs = await store.ListAsync<ProjectCost>(c => c.ProjectId == p.Id, ct);
        var billed = (await store.ListAsync<ProjectInvoice>(i => i.ProjectId == p.Id, ct)).Sum(i => i.Amount);
        var unbilled = time.Where(t => t.InvoiceNumber is null).Sum(t => t.Value) + costs.Where(c => c.Billable && c.InvoiceNumber is null).Sum(c => c.BillAmount)
            + (p.Billing == BillingMethod.FixedPrice ? p.Milestones.Where(m => m.Status == MilestoneStatus.Reached).Sum(m => m.Amount) : 0);
        var tasks = p.Tasks.OrderBy(t => t.Code).Select(t => new ProjectTaskDto(t.Code, t.Name, t.BudgetHours, t.BudgetCost, t.IsClosed,
            time.Where(x => x.TaskId == t.Id).Sum(x => x.Hours), time.Where(x => x.TaskId == t.Id).Sum(x => x.Cost) + costs.Where(c => c.TaskId == t.Id).Sum(c => c.Amount))).ToList();
        return new(p.Code, p.Name, p.Manager, p.CustomerCode, p.Branch, p.Billing, p.ContractValue, p.IncomeAccountCode, p.TaxCode, p.StartDate, p.EndDate, p.Status,
            tasks.Sum(t => t.BudgetHours), tasks.Sum(t => t.BudgetCost), tasks.Sum(t => t.Hours), tasks.Sum(t => t.Cost), billed, unbilled, tasks,
            [.. p.Members.OrderBy(m => m.UserName).Select(m => new ProjectMemberDto(m.UserName, m.Role, m.CostRate, m.BillRate))],
            [.. p.Milestones.OrderBy(m => m.Sequence).Select(m => new MilestoneDto(m.Id, m.Sequence, m.Name, m.DueDate, m.Amount, m.Status, m.ReachedOn, m.InvoiceNumber))]);
    }

    private static TimeEntryDto Dto(TimeEntry t, Project p) =>
        new(t.Id, p.Code, p.Tasks.FirstOrDefault(x => x.Id == t.TaskId)?.Code ?? string.Empty, t.Person, t.WorkDate, t.Hours, t.Description, t.Billable, t.Cost, t.Value,
            t.Status, t.ApprovedBy, t.RejectReason, t.InvoiceNumber);

    private static ProjectCostDto Dto(ProjectCost c, Project p) =>
        new(c.Id, p.Tasks.FirstOrDefault(x => x.Id == c.TaskId)?.Code ?? string.Empty, c.CostDate, c.Type, c.Description, c.Amount, c.Billable, c.BillAmount, c.Source,
            c.SourceKey, c.InvoiceNumber);

    private static ProjectInvoiceDto Dto(ProjectInvoice i) => new(i.Sequence, i.Reference, i.Kind, i.InvoiceNumber, i.Amount, i.InvoiceDate, i.UpTo);
}
