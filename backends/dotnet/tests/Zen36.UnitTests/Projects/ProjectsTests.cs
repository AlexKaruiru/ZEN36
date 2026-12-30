using System.Linq.Expressions;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Projects.Application;
using Zen36.Modules.Projects.Contracts;
using Zen36.Modules.Projects.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.UnitTests.Projects;

/// <summary>
/// Projects with in-memory fakes: a time-and-materials job (team rates, timesheet approval, costs with markup and from
/// another module, billing through AR with retry) and a fixed-price job billed by milestones. Today is 20 May 2027.
/// SQL guards need PostgreSQL (TEST_LOG).
/// </summary>
public sealed class ProjectsTests
{
    private readonly Store store = new();
    private readonly Receivables ar = new();
    private readonly Clock clock = new();
    private readonly User user = new() { Name = "pm" };

    private static CancellationToken Ct => CancellationToken.None;

    private ProjectService Service => new(store, store, user, clock, ar, new Books(), new Books(), new Books());

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static ReportArgs Args(params (string Key, object Value)[] values) => new(values.ToDictionary(v => v.Key, v => (object?)v.Value));

    [Fact]
    public async Task Time_and_materials_job_from_timesheets_to_an_invoice()
    {
        var s = Service;
        Assert.Equal("prj.invalid", (await s.CreateAsync(new("WEB", "Website", "pm", BillingMethod.TimeAndMaterials, new(2027, 5, 1)), Ct)).Error.Code); // no customer
        Assert.Equal("prj.not_found", (await s.CreateAsync(new("WEB", "Website", "pm", BillingMethod.TimeAndMaterials, new(2027, 5, 1), CustomerCode: "NOPE",
            IncomeAccountCode: "4300"), Ct)).Error.Code);
        Assert.Equal("prj.income_account", (await s.CreateAsync(new("WEB", "Website", "pm", BillingMethod.TimeAndMaterials, new(2027, 5, 1), CustomerCode: "ACME",
            IncomeAccountCode: "1000"), Ct)).Error.Code); // an asset
        Assert.Equal("prj.tax_code", (await s.CreateAsync(new("WEB", "Website", "pm", BillingMethod.TimeAndMaterials, new(2027, 5, 1), CustomerCode: "ACME",
            IncomeAccountCode: "4300", TaxCode: "OLD"), Ct)).Error.Code);
        Ok(await s.CreateAsync(new("web", "Website", "pm", BillingMethod.TimeAndMaterials, new(2027, 5, 1), CustomerCode: "acme", IncomeAccountCode: "4300", TaxCode: "s"), Ct));
        Ok(await s.AddTaskAsync("WEB", new("DESIGN", "Design", 40, 60_000), Ct));
        Ok(await s.AddTaskAsync("WEB", new("BUILD", "Build", 100, 150_000), Ct));
        Assert.Equal("prj.exists", (await s.AddTaskAsync("WEB", new("design", "Again"), Ct)).Error.Code);
        Ok(await s.SetMemberAsync("WEB", new("ann", 1_000, 2_500, "Designer"), Ct));
        Ok(await s.SetMemberAsync("WEB", new("ben", 1_200, 3_000), Ct));

        user.Name = "ann";
        Assert.Equal("prj.not_allowed", (await s.LogTimeAsync(new("WEB", "DESIGN", new(2027, 5, 3), 4, "Wireframes", Person: "ben"), Ct)).Error.Code);
        Assert.Equal("prj.invalid", (await s.LogTimeAsync(new("WEB", "DESIGN", new(2027, 5, 3), 1.1m, "Odd"), Ct)).Error.Code);
        Assert.Equal("prj.invalid", (await s.LogTimeAsync(new("WEB", "DESIGN", new(2027, 5, 21), 4, "Tomorrow"), Ct)).Error.Code);
        var t1 = Ok(await s.LogTimeAsync(new("WEB", "DESIGN", new(2027, 5, 3), 8, "Wireframes"), Ct));
        var t2 = Ok(await s.LogTimeAsync(new("WEB", "DESIGN", new(2027, 5, 4), 6, "Mock-ups"), Ct));
        Assert.Equal("prj.day_full", (await s.LogTimeAsync(new("WEB", "BUILD", new(2027, 5, 3), 17, "Too much"), Ct)).Error.Code);
        Assert.Equal((null, null, false), (t1.Cost, t1.Value, t1.CanDecide)); // not shown the rates
        var offered = Assert.Single(await s.TimeProjectsAsync(Ct));
        Assert.Equal(("WEB", true, "BUILD,DESIGN", "ann"), (offered.Code, offered.Billable, string.Join(',', offered.Tasks.Select(t => t.Code)), string.Join(',', offered.People)));
        Ok(await s.SubmitTimeAsync(t1.Id, Ct));
        Ok(await s.SubmitTimeAsync(t2.Id, Ct));
        user.Name = "ben";
        Assert.Equal("prj.not_allowed", (await s.LogTimeAsync(new("WEB", "BUILD", new(2027, 5, 3), 2, "x", Person: "zed"), Ct)).Error.Code);
        Assert.Equal("prj.not_allowed", (await s.ApproveTimeAsync(t1.Id, Ct)).Error.Code); // not the manager
        var t3 = Ok(await s.LogTimeAsync(new("WEB", "BUILD", new(2027, 5, 10), 5, "Pages"), Ct));
        Ok(await s.SubmitTimeAsync(t3.Id, Ct));
        var late = Ok(await s.LogTimeAsync(new("WEB", "BUILD", new(2027, 5, 18), 2, "Late fixes"), Ct)); // stays draft

        Assert.All(await s.TimeAsync(null, null, null, new(2027, 5, 1), new(2027, 5, 31), Ct), t => Assert.Equal("ben", t.Person)); // only one's own

        user.Name = "pm";
        Assert.Equal(["ann", "ben"], Assert.Single(await s.TimeProjectsAsync(Ct)).People);
        var waiting = await s.TimeAsync("web", null, TimeStatus.Submitted, new(2027, 5, 1), new(2027, 5, 31), Ct);
        Assert.Equal([(8_000m, 20_000m, true), (6_000m, 15_000m, true), (6_000m, 15_000m, true)], waiting.Select(t => (t.Cost!.Value, t.Value!.Value, t.CanDecide)));
        Assert.Equal("prj.not_member", (await s.LogTimeAsync(new("WEB", "BUILD", new(2027, 5, 3), 2, "x", Person: "zed"), Ct)).Error.Code);
        Ok(await s.ApproveTimeAsync(t1.Id, Ct));
        Assert.Equal("prj.time_state", (await s.ApproveTimeAsync(t1.Id, Ct)).Error.Code);
        Assert.Equal("prj.invalid", (await s.RejectTimeAsync(t2.Id, new(""), Ct)).Error.Code);
        Ok(await s.RejectTimeAsync(t2.Id, new("Split by screen"), Ct));
        Ok(await s.ApproveTimeAsync(t3.Id, Ct));
        user.Name = "ann";
        Ok(await s.SubmitTimeAsync(t2.Id, Ct)); // resubmitted after rejection
        user.Name = "pm";
        Ok(await s.ApproveTimeAsync(t2.Id, Ct));
        Assert.Equal("prj.time_state", (await s.DeleteTimeAsync(t3.Id, Ct)).Error.Code);

        var hosting = Ok(await s.AddCostAsync("WEB", new("BUILD", new(2027, 5, 12), CostType.Expense, "Hosting", 5_000, MarkupPercent: 10), Ct));
        Assert.Equal(5_500m, hosting.BillAmount);
        IProjectCosting costing = s;
        var fromAp = new ProjectCostCommand("WEB", "BUILD", new(2027, 5, 15), "Subcontract", "Copywriter bill", 12_000, true, "Payables", "ap:bill:77:1");
        Assert.True((await costing.RecordCostAsync(fromAp, Ct)).IsSuccess);
        Assert.True((await costing.RecordCostAsync(fromAp, Ct)).IsSuccess); // same key: once
        Assert.Equal(2, Ok(await s.CostsAsync("WEB", Ct)).Count);
        Assert.Equal("prj.cost_locked", (await s.DeleteCostAsync("WEB", Ok(await s.CostsAsync("WEB", Ct)).Single(c => c.Source == CostSource.Payables).Id, Ct)).Error.Code);

        Assert.Equal("prj.pending_time", (await s.SetStatusAsync("WEB", ProjectStatus.Completed, Ct)).Error.Code);

        // Up to 16 May: ann 14 h x 2,500, ben 5 h x 3,000, hosting 5,500 and the copywriter 12,000 (no markup from AP).
        var preview = Ok(await s.BillingAsync("WEB", new(2027, 5, 16), Ct));
        Assert.Equal((67_500m, "Acme Ltd", 4), (preview.Total, preview.CustomerName, preview.Lines.Count));
        Assert.Equal(preview.Total, preview.Lines.Sum(l => l.Amount));
        Assert.Equal(("WEB", 0m, 67_500m), Assert.Single((await s.BillingListAsync(Ct)).Select(b => (b.Code, b.Billed, b.Unbilled))));
        ar.FailNext = true;
        Assert.Equal("ar.down", (await s.BillAsync("WEB", new(new(2027, 5, 16)), Ct)).Error.Code);
        var inv = Ok(await s.BillAsync("WEB", new(new(2027, 5, 16)), Ct));
        Assert.Equal(("PRJ-WEB-1", 67_500m), (inv.Reference, inv.Amount));
        var cmd = ar.Created.Single();
        Assert.Equal(("ACME", "prj"), (cmd.CustomerCode, cmd.SourceModule));
        Assert.Equal([("WEB time: ann", 14m, 2_500m), ("WEB time: ben", 5m, 3_000m), ("WEB expense costs", 1m, 5_500m), ("WEB subcontract costs", 1m, 12_000m)],
            cmd.Lines.Select(l => (l.Description, l.Quantity, l.UnitPrice)));
        Assert.All(cmd.Lines, l => Assert.Equal(("4300", "S"), (l.IncomeAccountCode, l.TaxCode)));
        Assert.Equal("prj.nothing_to_bill", (await s.BillAsync("WEB", new(new(2027, 5, 16)), Ct)).Error.Code);

        var project = Ok(await s.GetAsync("WEB", Ct));
        Assert.Equal((19m, 37_000m, 67_500m, 0m), (project.Hours, project.Cost, project.Billed, project.Unbilled));
        Assert.Equal((14m, 14_000m), (project.Tasks.Single(t => t.Code == "DESIGN").Hours, project.Tasks.Single(t => t.Code == "DESIGN").Cost));

        var reports = new ProjectReportSource(store, s, user);
        var summary = Ok(await reports.RunAsync("prj.summary", Args(), Ct));
        Assert.Equal(new object?[] { "WEB", "Website", "ACME", "TimeAndMaterials", "Active", 210_000m, 19m, 37_000m, 67_500m, 0m, 30_500m, 17.6m }, summary.Rows.Single());
        var sheets = Ok(await reports.RunAsync("prj.timesheets", Args(("from", new DateOnly(2027, 5, 1)), ("to", new DateOnly(2027, 5, 31))), Ct));
        Assert.Equal([("ann", 14m), ("ben", 5m)], sheets.Rows.Select(r => ((string)r[0]!, (decimal)r[2]!)));
        Assert.True((await s.DeleteTimeAsync(late.Id, Ct)).IsSuccess); // a draft goes
        Ok(await s.SetStatusAsync("WEB", ProjectStatus.Completed, Ct));
        Ok(await s.SetStatusAsync("WEB", ProjectStatus.Closed, Ct));
        Assert.Equal("prj.not_active", (await s.AddTaskAsync("WEB", new("MORE", "More"), Ct)).Error.Code);
    }

    [Fact]
    public async Task Fixed_price_job_billed_by_milestones()
    {
        var s = Service;
        Assert.Equal("prj.invalid", (await s.CreateAsync(new("FIT", "Office fit-out", "pm", BillingMethod.FixedPrice, new(2027, 5, 1), CustomerCode: "ACME",
            IncomeAccountCode: "4310"), Ct)).Error.Code); // no contract value
        Ok(await s.CreateAsync(new("FIT", "Office fit-out", "pm", BillingMethod.FixedPrice, new(2027, 5, 1), CustomerCode: "ACME", ContractValue: 1_000_000,
            IncomeAccountCode: "4310"), Ct));
        Ok(await s.AddTaskAsync("FIT", new("WORKS", "Works", 0, 700_000), Ct));
        Ok(await s.SetMemberAsync("FIT", new("cal", 800, 0), Ct));
        var p = Ok(await s.AddMilestoneAsync("FIT", new("Deposit", new(2027, 5, 1), 300_000), Ct));
        Ok(await s.AddMilestoneAsync("FIT", new("Handover", new(2027, 7, 1), 700_000), Ct));
        Assert.Equal("prj.over_contract", (await s.AddMilestoneAsync("FIT", new("Extra", new(2027, 7, 2), 1), Ct)).Error.Code);
        var deposit = p.Milestones.Single(m => m.Sequence == 1);

        Assert.Equal("prj.milestone_state", (await s.InvoiceMilestoneAsync("FIT", deposit.Id, Ct)).Error.Code); // not reached
        Assert.Equal("prj.over_contract", (await s.UpdateMilestoneAsync("FIT", deposit.Id, new("Deposit", new(2027, 5, 1), 300_001), Ct)).Error.Code);
        var renamed = Ok(await s.UpdateMilestoneAsync("FIT", deposit.Id, new("Down payment", new(2027, 5, 2), 300_000), Ct)).Milestones[0];
        Assert.Equal(("Down payment", new DateOnly(2027, 5, 2)), (renamed.Name, renamed.DueDate));
        Ok(await s.ReachMilestoneAsync("FIT", deposit.Id, Ct));
        Assert.Equal("prj.milestone_state", (await s.UpdateMilestoneAsync("FIT", deposit.Id, new("Deposit", new(2027, 5, 1), 1), Ct)).Error.Code);
        user.Name = "cal";
        var t = Ok(await s.LogTimeAsync(new("FIT", "WORKS", new(2027, 5, 19), 8, "Partitions"), Ct));
        Assert.False(t.Billable); // fixed price: time is cost only
        Ok(await s.SubmitTimeAsync(t.Id, Ct));
        Assert.Equal("prj.not_allowed", (await s.ApproveTimeAsync(t.Id, Ct)).Error.Code);
        user.Name = "pm";
        t = Ok(await s.ApproveTimeAsync(t.Id, Ct));
        Assert.Equal((6_400m, 0m), (t.Cost, t.Value));
        Ok(await s.SetMemberAsync("FIT", new("pm", 1_500, 0), Ct));
        var own = Ok(await s.LogTimeAsync(new("FIT", "WORKS", new(2027, 5, 19), 1, "Site visit"), Ct));
        Ok(await s.SubmitTimeAsync(own.Id, Ct));
        Assert.Equal("prj.same_person", (await s.ApproveTimeAsync(own.Id, Ct)).Error.Code);

        var wip = Ok(await new ProjectReportSource(store, s, user).RunAsync("prj.wip", Args(), Ct));
        Assert.Equal(new object?[] { "FIT", "ACME", 0m, 0m, 300_000m, 300_000m }, wip.Rows.Single());
        Assert.Equal("prj.not_billable", (await s.BillAsync("FIT", new(), Ct)).Error.Code);
        Assert.Equal(300_000m, Assert.Single(await s.BillingListAsync(Ct)).Unbilled);
        Assert.Empty(Ok(await s.BillingAsync("FIT", null, Ct)).Lines);

        ar.Existing = new(Guid.NewGuid(), "INV-900", 300_000, true); // an earlier try made the AR invoice
        var inv = Ok(await s.InvoiceMilestoneAsync("FIT", deposit.Id, Ct));
        Assert.Equal(("PRJ-FIT-1", "INV-900", ProjectInvoiceKind.Milestone, true), (inv.Reference, inv.InvoiceNumber, inv.Kind, inv.Posted));
        Assert.Empty(ar.Created);
        var after = Ok(await s.GetAsync("FIT", Ct));
        Assert.Equal((MilestoneStatus.Invoiced, 300_000m, 0m, 6_400m), (after.Milestones[0].Status, after.Billed, after.Unbilled, after.Cost));

        // Finance rejects it: the milestone can be invoiced again.
        Assert.Equal("prj.invoice_not_rejected", (await s.FreeInvoiceAsync("FIT", 1, Ct)).Error.Code);
        ar.Existing = ar.Existing with { Posted = false, Rejected = true };
        Assert.Equal((true, false), Ok(await s.FreeInvoiceAsync("FIT", 1, Ct)) is var freed ? (freed.Rejected, freed.CanFree) : default);
        after = Ok(await s.GetAsync("FIT", Ct));
        Assert.Equal((MilestoneStatus.Reached, 0m, 300_000m), (after.Milestones[0].Status, after.Billed, after.Unbilled));
        ar.Existing = null;
        Assert.Equal("PRJ-FIT-2", Ok(await s.InvoiceMilestoneAsync("FIT", deposit.Id, Ct)).Reference);
        Assert.Equal("prj.invoiced", (await s.UpdateAsync("FIT", new("Office fit-out", "pm", BillingMethod.TimeAndMaterials, new(2027, 5, 1), CustomerCode: "ACME",
            IncomeAccountCode: "4310"), Ct)).Error.Code);
    }

    private sealed class Store : IProjectRepository, IProjectUnitOfWork
    {
        private readonly List<Entity> rows = [];

        public Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
            where T : Entity
        {
            var test = where?.Compile() ?? (_ => true);
            return Task.FromResult(rows.OfType<T>().Where(test).ToList());
        }

        public void Add<T>(T entity)
            where T : Entity => rows.Add(entity);

        public void Remove<T>(T entity)
            where T : Entity => rows.Remove(entity);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class Receivables : IReceivablesService
    {
        public List<CreateArInvoiceCommand> Created { get; } = [];

        public bool FailNext { get; set; }

        public ExistingArInvoice? Existing { get; set; }

        public Task<Result<ArInvoiceCreated>> CreateInvoiceAsync(CreateArInvoiceCommand command, CancellationToken cancellationToken)
        {
            if (FailNext)
            {
                FailNext = false;
                return Task.FromResult(Result<ArInvoiceCreated>.Failure(Error.Rule("ar.down", "AR is not available.")));
            }

            Created.Add(command);
            return Task.FromResult(Result<ArInvoiceCreated>.Success(new(Guid.NewGuid(), $"INV-{Created.Count:000}", command.Lines.Sum(l => l.Quantity * l.UnitPrice), true)));
        }

        public Task<CustomerInfo?> GetCustomerAsync(string customerCode, CancellationToken cancellationToken) =>
            Task.FromResult(customerCode == "ACME" ? new CustomerInfo("ACME", "Acme Ltd", "KES", true, true) : null);

        public Task<CustomerCredit?> GetCreditAsync(string customerCode, CancellationToken cancellationToken) => Task.FromResult<CustomerCredit?>(null);

        public Task<ExistingArInvoice?> FindInvoiceAsync(string customerCode, string reference, CancellationToken cancellationToken) => Task.FromResult(Existing);
    }

    private sealed class Books : IChartOfAccounts, ITaxCodeList, ICustomerList
    {
        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>([.. codes.Select(c => new LedgerAccountInfo(c, c, c[0] == '4' ? "Income" : "Asset", true))]);

        public Task<IReadOnlyList<TaxCodeInfo>> ListUsableAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<TaxCodeInfo>>([new("S", "Standard", 16)]);

        public Task<IReadOnlyList<CustomerName>> ListNamesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CustomerName>>([new("ACME", "Acme Ltd", true)]);
    }

    private sealed class User : ICurrentUser
    {
        public string Name { get; set; } = string.Empty;

        public string? UserName => Name;

        public bool HasPermission(string permission) => false;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 5, 20, 9, 0, 0, TimeSpan.Zero);
    }
}
