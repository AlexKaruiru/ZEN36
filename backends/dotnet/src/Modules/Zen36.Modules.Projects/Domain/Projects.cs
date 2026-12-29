using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Projects.Domain;

public static class PrjErrors
{
    public static Error Invalid(string message) => Error.Validation("prj.invalid", message);

    public static Error NotFound(string what, string key) => Error.NotFound("prj.not_found", $"{what} '{key}' was not found.");

    public static Error Exists(string what, string key) => Error.Conflict("prj.exists", $"{what} '{key}' already exists.");

    public static Error Rule(string code, string message) => Error.Rule($"prj.{code}", message);

    public static Error NotActive(string code) => Rule("not_active", $"Project {code} is not active.");

    internal static Result Code(string? value, int max, string what, out string normalized)
    {
        normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length is 0 || normalized.Length > max || normalized.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '/' or '_' or '.'))
            ? Invalid($"{what}: 1 to {max} letters, digits, '-', '/', '_' or '.'.")
            : Result.Success();
    }

    internal static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

    internal static bool Money(decimal value) => value >= 0 && decimal.Round(value, 2) == value;

    internal static string? Opt(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>How the customer pays: not at all (internal), by milestones of a fixed price, or for time and costs.</summary>
public enum BillingMethod
{
    NonBillable = 1,
    FixedPrice = 2,
    TimeAndMaterials = 3,
}

public enum ProjectStatus
{
    Active = 1,
    OnHold = 2,
    Completed = 3,
    Closed = 4,
}

/// <summary>A project (job) with its tasks (work breakdown), team with cost and bill rates, and milestones.</summary>
public sealed class Project : AuditableEntity
{
    private readonly List<ProjectTask> tasks = [];
    private readonly List<ProjectMember> members = [];
    private readonly List<Milestone> milestones = [];

    private Project() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string Manager { get; private set; } = string.Empty;

    public string? CustomerCode { get; private set; }

    public string? Branch { get; private set; }

    public BillingMethod Billing { get; private set; }

    public decimal ContractValue { get; private set; }

    public string? IncomeAccountCode { get; private set; }

    public string? TaxCode { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public ProjectStatus Status { get; private set; }

    public IReadOnlyList<ProjectTask> Tasks => tasks;

    public IReadOnlyList<ProjectMember> Members => members;

    public IReadOnlyList<Milestone> Milestones => milestones;

    public bool IsActive => Status == ProjectStatus.Active;

    public static Result<Project> Create(string code, string name, string manager, BillingMethod billing, DateOnly start, DateOnly? end, string? customerCode,
        decimal contractValue, string? incomeAccountCode, string? taxCode, string? branch)
    {
        if (PrjErrors.Code(code, 20, "Project code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        var p = new Project { Code = c, Status = ProjectStatus.Active };
        var set = p.Update(name, manager, billing, start, end, customerCode, contractValue, incomeAccountCode, taxCode, branch);
        return set.IsFailure ? set.Error : p;
    }

    public Result Update(string name, string manager, BillingMethod billing, DateOnly start, DateOnly? end, string? customerCode, decimal contractValue,
        string? incomeAccountCode, string? taxCode, string? branch)
    {
        if (!PrjErrors.Text(name, 200) || !PrjErrors.Text(manager, 100))
        {
            return PrjErrors.Invalid("Name (up to 200) and manager (a user name) are required.");
        }

        if (!Enum.IsDefined(billing) || end < start || !PrjErrors.Money(contractValue))
        {
            return PrjErrors.Invalid("Check the billing method, the dates (end on or after start) and the contract value.");
        }

        var billable = billing != BillingMethod.NonBillable;
        if (billable && (PrjErrors.Opt(customerCode) is null || PrjErrors.Opt(incomeAccountCode) is null))
        {
            return PrjErrors.Invalid("A billable project needs a customer and an income account.");
        }

        if (billing == BillingMethod.FixedPrice && (contractValue <= 0 || contractValue < milestones.Sum(m => m.Amount)))
        {
            return PrjErrors.Invalid("A fixed-price project needs a contract value of at least its milestones.");
        }

        (Name, Manager, Billing, StartDate, EndDate) = (name.Trim(), manager.Trim(), billing, start, end);
        CustomerCode = billable ? PrjErrors.Opt(customerCode)!.ToUpperInvariant() : null;
        IncomeAccountCode = billable ? PrjErrors.Opt(incomeAccountCode) : null;
        TaxCode = billable ? PrjErrors.Opt(taxCode)?.ToUpperInvariant() : null;
        ContractValue = billing == BillingMethod.FixedPrice ? contractValue : 0;
        Branch = PrjErrors.Opt(branch);
        return Result.Success();
    }

    /// <summary>Active ↔ on hold → completed → closed (closed is final; completed can be reopened).</summary>
    public Result SetStatus(ProjectStatus status)
    {
        var allowed = (Status, status) switch
        {
            (ProjectStatus.Closed, _) => false,
            (_, ProjectStatus.Closed) => Status == ProjectStatus.Completed,
            _ => Enum.IsDefined(status) && status != Status,
        };
        if (!allowed)
        {
            return PrjErrors.Rule("status", $"Project {Code} cannot go from {Status} to {status}.");
        }

        Status = status;
        return Result.Success();
    }

    public Result<ProjectTask> AddTask(string code, string name, decimal budgetHours, decimal budgetCost)
    {
        if (PrjErrors.Code(code, 20, "Task code", out var c) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (!PrjErrors.Text(name, 200) || budgetHours < 0 || !PrjErrors.Money(budgetCost))
        {
            return PrjErrors.Invalid("Task name (up to 200) and budgets of zero or more are required.");
        }

        if (tasks.Any(t => t.Code == c))
        {
            return PrjErrors.Exists("Task", c);
        }

        var task = new ProjectTask(Id, c, name.Trim(), budgetHours, budgetCost);
        tasks.Add(task);
        return task;
    }

    public ProjectTask? Task(string? code) => tasks.FirstOrDefault(t => t.Code == (code ?? string.Empty).Trim().ToUpperInvariant());

    /// <summary>Adds the person to the team or changes their role and rates (new time uses the new rates).</summary>
    public Result<ProjectMember> SetMember(string userName, string? role, decimal costRate, decimal billRate)
    {
        if (!PrjErrors.Text(userName, 100) || !PrjErrors.Money(costRate) || !PrjErrors.Money(billRate))
        {
            return PrjErrors.Invalid("User name and hourly cost and bill rates of zero or more are required.");
        }

        var name = userName.Trim();
        var member = members.FirstOrDefault(m => string.Equals(m.UserName, name, StringComparison.OrdinalIgnoreCase));
        if (member is null)
        {
            member = new ProjectMember(Id, name);
            members.Add(member);
        }

        member.Set(PrjErrors.Opt(role), costRate, billRate);
        return member;
    }

    public ProjectMember? Member(string? userName) => members.FirstOrDefault(m => string.Equals(m.UserName, userName?.Trim(), StringComparison.OrdinalIgnoreCase));

    public Result<Milestone> AddMilestone(string name, DateOnly dueDate, decimal amount)
    {
        if (Billing != BillingMethod.FixedPrice)
        {
            return PrjErrors.Rule("not_fixed_price", "Milestones are for fixed-price projects.");
        }

        if (!PrjErrors.Text(name, 200) || amount <= 0 || !PrjErrors.Money(amount))
        {
            return PrjErrors.Invalid("Milestone name and an amount above zero are required.");
        }

        if (milestones.Sum(m => m.Amount) + amount > ContractValue)
        {
            return PrjErrors.Rule("over_contract", $"Milestones would exceed the contract value {ContractValue:N2}.");
        }

        var milestone = new Milestone(Id, milestones.Count + 1, name.Trim(), dueDate, amount);
        milestones.Add(milestone);
        return milestone;
    }

    /// <summary>Corrects a milestone that is not reached yet.</summary>
    public Result UpdateMilestone(Milestone milestone, string name, DateOnly dueDate, decimal amount)
    {
        if (milestone.Status != MilestoneStatus.Pending)
        {
            return PrjErrors.Rule("milestone_state", $"Milestone {milestone.Sequence} is {milestone.Status}: only one not reached yet is changed.");
        }

        if (!PrjErrors.Text(name, 200) || amount <= 0 || !PrjErrors.Money(amount))
        {
            return PrjErrors.Invalid("Milestone name and an amount above zero are required.");
        }

        if (milestones.Where(m => m != milestone).Sum(m => m.Amount) + amount > ContractValue)
        {
            return PrjErrors.Rule("over_contract", $"Milestones would exceed the contract value {ContractValue:N2}.");
        }

        milestone.Set(name.Trim(), dueDate, amount);
        return Result.Success();
    }
}

public sealed class ProjectTask : Entity
{
    private ProjectTask() { } // EF Core

    internal ProjectTask(Guid projectId, string code, string name, decimal budgetHours, decimal budgetCost) =>
        (ProjectId, Code, Name, BudgetHours, BudgetCost) = (projectId, code, name, budgetHours, budgetCost);

    public Guid ProjectId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public decimal BudgetHours { get; private set; }

    public decimal BudgetCost { get; private set; }

    public bool IsClosed { get; private set; }

    public Result Update(string name, decimal budgetHours, decimal budgetCost, bool closed)
    {
        if (!PrjErrors.Text(name, 200) || budgetHours < 0 || !PrjErrors.Money(budgetCost))
        {
            return PrjErrors.Invalid("Task name (up to 200) and budgets of zero or more are required.");
        }

        (Name, BudgetHours, BudgetCost, IsClosed) = (name.Trim(), budgetHours, budgetCost, closed);
        return Result.Success();
    }
}

public sealed class ProjectMember : Entity
{
    private ProjectMember() { } // EF Core

    internal ProjectMember(Guid projectId, string userName) => (ProjectId, UserName) = (projectId, userName);

    public Guid ProjectId { get; private set; }

    public string UserName { get; private set; } = string.Empty;

    public string? Role { get; private set; }

    public decimal CostRate { get; private set; }

    public decimal BillRate { get; private set; }

    internal void Set(string? role, decimal costRate, decimal billRate) => (Role, CostRate, BillRate) = (role, costRate, billRate);
}

public enum MilestoneStatus
{
    Pending = 1,
    Reached = 2,
    Invoiced = 3,
}

public sealed class Milestone : Entity
{
    private Milestone() { } // EF Core

    internal Milestone(Guid projectId, int sequence, string name, DateOnly dueDate, decimal amount) =>
        (ProjectId, Sequence, Name, DueDate, Amount, Status) = (projectId, sequence, name, dueDate, amount, MilestoneStatus.Pending);

    public Guid ProjectId { get; private set; }

    public int Sequence { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public DateOnly DueDate { get; private set; }

    public decimal Amount { get; private set; }

    public MilestoneStatus Status { get; private set; }

    public DateOnly? ReachedOn { get; private set; }

    public string? InvoiceNumber { get; private set; }

    public Result Reach(DateOnly on)
    {
        if (Status != MilestoneStatus.Pending)
        {
            return PrjErrors.Rule("milestone_state", $"Milestone {Sequence} is {Status}.");
        }

        (Status, ReachedOn) = (MilestoneStatus.Reached, on);
        return Result.Success();
    }

    internal void Set(string name, DateOnly dueDate, decimal amount) => (Name, DueDate, Amount) = (name, dueDate, amount);

    internal void Invoiced(string invoiceNumber) => (Status, InvoiceNumber) = (MilestoneStatus.Invoiced, invoiceNumber);

    /// <summary>Its invoice was rejected: it can be billed again.</summary>
    internal void Free() => (Status, InvoiceNumber) = (MilestoneStatus.Reached, null);
}

public enum TimeStatus
{
    Draft = 1,
    Submitted = 2,
    Approved = 3,
    Rejected = 4,
}

/// <summary>Hours a person worked on a task on a day, at the cost and bill rates of the team when entered.</summary>
public sealed class TimeEntry : AuditableEntity
{
    private TimeEntry() { } // EF Core

    public Guid ProjectId { get; private set; }

    public Guid TaskId { get; private set; }

    public string Person { get; private set; } = string.Empty;

    public DateOnly WorkDate { get; private set; }

    public decimal Hours { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public bool Billable { get; private set; }

    public decimal CostRate { get; private set; }

    public decimal BillRate { get; private set; }

    public TimeStatus Status { get; private set; }

    public string? ApprovedBy { get; private set; }

    public string? RejectReason { get; private set; }

    public string? InvoiceNumber { get; private set; }

    public decimal Cost => decimal.Round(Hours * CostRate, 2, MidpointRounding.AwayFromZero);

    public decimal Value => Billable ? decimal.Round(Hours * BillRate, 2, MidpointRounding.AwayFromZero) : 0;

    public static Result<TimeEntry> Create(Project project, ProjectTask task, ProjectMember member, DateOnly date, decimal hours, string description, bool billable)
    {
        if (hours <= 0 || hours > 24 || hours * 4 != decimal.Truncate(hours * 4) || !PrjErrors.Text(description, 500))
        {
            return PrjErrors.Invalid("Hours in quarters from 0.25 to 24 and a description (up to 500) are required.");
        }

        return new TimeEntry
        {
            ProjectId = project.Id, TaskId = task.Id, Person = member.UserName, WorkDate = date, Hours = hours, Description = description.Trim(),
            Billable = billable && project.Billing == BillingMethod.TimeAndMaterials, CostRate = member.CostRate, BillRate = member.BillRate, Status = TimeStatus.Draft,
        };
    }

    public Result Submit() => Move(Status is TimeStatus.Draft or TimeStatus.Rejected, TimeStatus.Submitted);

    public Result Approve(string by)
    {
        if (string.Equals(by, Person, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Forbidden("prj.same_person", "Your own time is approved by someone else.");
        }

        var moved = Move(Status == TimeStatus.Submitted, TimeStatus.Approved);
        if (moved.IsSuccess)
        {
            (ApprovedBy, RejectReason) = (by, null);
        }

        return moved;
    }

    public Result Reject(string by, string reason)
    {
        if (!PrjErrors.Text(reason, 300))
        {
            return PrjErrors.Invalid("A reason (up to 300) is required.");
        }

        var moved = Move(Status == TimeStatus.Submitted, TimeStatus.Rejected);
        if (moved.IsSuccess)
        {
            (ApprovedBy, RejectReason) = (by, reason.Trim());
        }

        return moved;
    }

    public bool CanEdit => Status is TimeStatus.Draft or TimeStatus.Rejected;

    internal void Invoiced(string invoiceNumber) => InvoiceNumber = invoiceNumber;

    /// <summary>Its invoice was rejected: it can be billed again.</summary>
    internal void Free() => InvoiceNumber = null;

    private Result Move(bool allowed, TimeStatus to)
    {
        if (!allowed)
        {
            return PrjErrors.Rule("time_state", $"Time entry is {Status}.");
        }

        Status = to;
        return Result.Success();
    }
}

public enum CostType
{
    Material = 1,
    Expense = 2,
    Subcontract = 3,
    Labour = 4,
    Other = 5,
}

/// <summary>Where a cost came from: typed in, or sent by another module (a supplier bill, a stock issue, payroll).</summary>
public enum CostSource
{
    Manual = 1,
    Payables = 2,
    Inventory = 3,
    Payroll = 4,
    Other = 5,
}

/// <summary>A cost booked to a project task; billable costs are recharged at amount plus markup on time-and-materials projects.</summary>
public sealed class ProjectCost : AuditableEntity
{
    private ProjectCost() { } // EF Core

    public Guid ProjectId { get; private set; }

    public Guid TaskId { get; private set; }

    public DateOnly CostDate { get; private set; }

    public CostType Type { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public bool Billable { get; private set; }

    public decimal BillAmount { get; private set; }

    public CostSource Source { get; private set; }

    /// <summary>Unique per source document line, so a module sending the same cost twice records it once.</summary>
    public string? SourceKey { get; private set; }

    public string? InvoiceNumber { get; private set; }

    public static Result<ProjectCost> Create(Project project, ProjectTask task, DateOnly date, CostType type, string description, decimal amount, bool billable,
        decimal markupPercent, CostSource source, string? sourceKey)
    {
        if (!Enum.IsDefined(type) || !Enum.IsDefined(source) || !PrjErrors.Text(description, 300) || amount == 0 || decimal.Round(amount, 2) != amount
            || markupPercent is < 0 or > 1000 || (sourceKey?.Length ?? 0) > 100)
        {
            return PrjErrors.Invalid("Type, description (up to 300), a non-zero amount in cents and a markup from 0 to 1000% are required.");
        }

        var bill = billable && project.Billing == BillingMethod.TimeAndMaterials;
        return new ProjectCost
        {
            ProjectId = project.Id, TaskId = task.Id, CostDate = date, Type = type, Description = description.Trim(), Amount = amount, Billable = bill,
            BillAmount = bill ? decimal.Round(amount * (100 + markupPercent) / 100, 2, MidpointRounding.AwayFromZero) : 0, Source = source,
            SourceKey = PrjErrors.Opt(sourceKey),
        };
    }

    internal void Invoiced(string invoiceNumber) => InvoiceNumber = invoiceNumber;

    /// <summary>Its invoice was rejected: it can be billed again.</summary>
    internal void Free() => InvoiceNumber = null;
}

public enum ProjectInvoiceKind
{
    TimeAndMaterials = 1,
    Milestone = 2,
}

/// <summary>An AR invoice raised for the project; Reference is "PRJ-{code}-{sequence}" so a retry finds the invoice already made.</summary>
public sealed class ProjectInvoice : Entity
{
    private ProjectInvoice() { } // EF Core

    internal ProjectInvoice(Guid projectId, int sequence, string reference, ProjectInvoiceKind kind, string invoiceNumber, decimal amount, DateOnly invoiceDate, DateOnly? upTo) =>
        (ProjectId, Sequence, Reference, Kind, InvoiceNumber, Amount, InvoiceDate, UpTo) = (projectId, sequence, reference, kind, invoiceNumber, amount, invoiceDate, upTo);

    public Guid ProjectId { get; private set; }

    public int Sequence { get; private set; }

    public string Reference { get; private set; } = string.Empty;

    public ProjectInvoiceKind Kind { get; private set; }

    public string InvoiceNumber { get; private set; } = string.Empty;

    /// <summary>Set when its hours, costs or milestone were freed because finance rejected it; it then no longer counts as billed.</summary>
    public DateOnly? RejectedOn { get; private set; }

    internal void Reject(DateOnly on) => RejectedOn = on;

    public decimal Amount { get; private set; }

    public DateOnly InvoiceDate { get; private set; }

    public DateOnly? UpTo { get; private set; }
}
