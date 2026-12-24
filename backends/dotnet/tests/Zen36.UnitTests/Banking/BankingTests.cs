using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Zen36.Modules.Banking;
using Zen36.Modules.Banking.Application;
using Zen36.Modules.Banking.Domain;
using Zen36.Modules.Hr.Contracts;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.UnitTests.Banking;

/// <summary>
/// Banking pack with in-memory fakes: HR joiners, movers and leavers turned into core banking access requests with
/// maker-checker and a gateway that can fail; core banking GL totals mapped and posted. Today is 10 March 2027.
/// SQL guards need PostgreSQL (TEST_LOG).
/// </summary>
public sealed class BankingTests
{
    private readonly Store store = new();
    private readonly Staff staff = new();
    private readonly Org org = new();
    private readonly Gateway gateway = new();
    private readonly Posting posting = new();
    private readonly Clock clock = new();
    private readonly User user = new() { Name = "maker" };
    private readonly BankingOptions options = new();

    private static CancellationToken Ct => CancellationToken.None;

    private BankingSetupService Setup => new(store, store, org, new Accounts());

    private AccessService Access => new(store, store, user, clock, staff, org, gateway, Options.Create(options));

    private CoreGlService Gl => new(store, store, user, posting);

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static ReportArgs Args(params (string Key, object Value)[] values) => new(values.ToDictionary(v => v.Key, v => (object?)v.Value));

    [Fact]
    public async Task Joiners_movers_and_leavers_reach_core_banking_through_maker_checker()
    {
        var s = Setup;
        Ok(await s.SetBranchMapAsync(new("NRB", "001"), Ct));
        Ok(await s.SetBranchMapAsync(new("msa", "002"), Ct));
        Assert.Equal("bnk.not_found", (await s.SetBranchMapAsync(new("NRB-OPS", "003"), Ct)).Error.Code); // a department, not a branch
        Ok(await s.SetRoleMapAsync(new("Teller", ["teller"]), Ct));
        Ok(await s.SetRoleMapAsync(new("Teller", ["TELLER", "CASH-OFFICER"], "NRB-OPS"), Ct));
        Ok(await s.SetRoleMapAsync(new("Manager", ["BRANCH-MGR", "APPROVER"]), Ct));
        Assert.Equal("bnk.invalid", (await s.SetRoleMapAsync(new("Clerk", []), Ct)).Error.Code);
        Assert.Equal(3, (await s.RoleMapsAsync(Ct)).Count);

        staff.People.AddRange([
            new("E1", "Ann Wanjiku", "NRB-OPS", "Teller", new(2027, 3, 1), null),
            new("E2", "Ben Otieno", "MSA", "Manager", new(2020, 1, 6), null),
            new("E3", "Cy Kiprop", "Marketing", "Teller", new(2025, 2, 1), null), // no branch for Marketing
            new("E4", "Dee Mwangi", "MSA", "Clerk", new(2025, 2, 1), null),      // no roles for Clerk
            new("E5", "Eve Njeri", "MSA", "Teller", new(2019, 4, 1), new(2027, 3, 1)),
            new("E9", "Fay Ali", "NRB", "Teller", new(2027, 4, 1), null),        // starts next month
        ]);
        var a = Access;
        Ok(await a.RegisterAsync(new("E2", "Ben Otieno", "BOTIENO", "002", ["TELLER"]), Ct));
        Ok(await a.RegisterAsync(new("E5", "Eve Njeri", "ENJERI", "002", ["TELLER"]), Ct));
        Ok(await a.RegisterAsync(new("X99", "Old contractor", "XCON", "001", ["VIEWER"]), Ct));

        var sync = Ok(await a.SyncAsync(null, Ct));
        Assert.Equal([("E1", AccessKind.Create, "001", "CASH-OFFICER,TELLER", AccessStatus.PendingApproval), ("E2", AccessKind.Change, "002", "APPROVER,BRANCH-MGR", AccessStatus.PendingApproval),
            ("E5", AccessKind.Disable, "002", "TELLER", AccessStatus.Approved)], sync.Raised.Select(r => (r.StaffCode, r.Kind, r.CoreBranchCode, string.Join(',', r.Roles), r.Status)));
        Assert.Equal(["E3", "E4"], sync.Skipped.Select(x => x.StaffCode));
        Assert.Equal(["X99"], sync.UnknownStaff);
        Assert.Empty(Ok(await a.SyncAsync(null, Ct)).Raised); // open requests are left alone

        var leavers = Ok(await new BankingReportSource(store, staff, clock).RunAsync("bnk.leavers", Args(), Ct));
        Assert.Equal(new object?[] { "E5", "Eve Njeri", new DateOnly(2027, 3, 1), 9, "ENJERI", sync.Raised[2].Number, "Approved" }, leavers.Rows.Single());

        var (create, change, disable) = (sync.Raised[0].Number, sync.Raised[1].Number, sync.Raised[2].Number);
        Assert.Equal("bnk.same_person", (await a.ApproveAsync(create, Ct)).Error.Code);
        user.Name = "checker";
        Ok(await a.ApproveAsync(create, Ct));
        Ok(await a.ApproveAsync(change, Ct));
        Assert.Equal("bnk.disable_stays", (await a.RejectAsync(disable, new("No"), Ct)).Error.Code);

        Assert.Equal("bnk.gateway_off", (await a.ProcessAsync(Ct)).Error.Code);
        gateway.On = true;
        gateway.FailFor = "E1";
        var run = Ok(await a.ProcessAsync(Ct));
        Assert.Equal((2, 1), (run.Done, run.Failed));
        Assert.Equal("E5", gateway.Sent[0].StaffCode); // disables go first
        Assert.Equal("ENJERI", gateway.Sent[0].CoreUserId);
        gateway.FailFor = null;
        Assert.Equal((1, 0), Ok(await a.ProcessAsync(Ct)) is var again ? (again.Done, again.Failed) : default);

        var users = await a.CoreUsersAsync(null, Ct);
        Assert.Equal([("E1", "SIM-E1", "001", CoreUserStatus.Active), ("E2", "BOTIENO", "002", CoreUserStatus.Active), ("E5", "ENJERI", "002", CoreUserStatus.Disabled),
            ("X99", "XCON", "001", CoreUserStatus.Active)], users.Select(u => (u.StaffCode, u.CoreUserId, u.CoreBranchCode, u.Status)));
        Assert.Equal(["APPROVER", "BRANCH-MGR"], users[1].Roles);
        Assert.Equal(2, (await a.RequestsAsync(AccessStatus.Done, "e1", Ct)).Single().Attempts);

        Assert.Equal("bnk.kind", (await a.RaiseAsync(new("E1", AccessKind.Create), Ct)).Error.Code);
        Assert.Equal("bnk.not_found", (await a.RaiseAsync(new("E7", AccessKind.Create), Ct)).Error.Code);
        var manual = Ok(await a.RaiseAsync(new("E3", AccessKind.Create, "001", ["teller"], "Covering Nairobi"), Ct));
        Assert.Equal((AccessReason.Manual, "TELLER", AccessStatus.PendingApproval), (manual.Reason, string.Join(',', manual.Roles), manual.Status));
        Assert.Equal("bnk.open_request", (await a.RaiseAsync(new("E3", AccessKind.Create), Ct)).Error.Code);
        Assert.Equal("bnk.unmapped", (await a.RaiseAsync(new("E4", AccessKind.Create), Ct)).Error.Code);

        var register = Ok(await new BankingReportSource(store, staff, clock).RunAsync("bnk.access_register", Args(("date", new DateOnly(2027, 3, 10))), Ct));
        Assert.Equal(["E1", "E2", "X99"], register.Rows.Select(r => (string)r[0]!));
        Assert.Empty(Ok(await new BankingReportSource(store, staff, clock).RunAsync("bnk.leavers", Args(), Ct)).Rows);

        // E1 leaves while a change for them waits: the change is dropped and a disable raised.
        user.Name = "maker";
        Ok(await a.RaiseAsync(new("E1", AccessKind.Change, Roles: ["TELLER"]), Ct));
        staff.People[0] = staff.People[0] with { ExitDate = new(2027, 3, 9) };
        var left = Ok(await a.SyncAsync(null, Ct));
        Assert.Equal(("E1", AccessKind.Disable, AccessReason.Leaver), (left.Raised.Single().StaffCode, left.Raised.Single().Kind, left.Raised.Single().Reason));
        Assert.Equal("Superseded: the staff member left.", (await a.RequestsAsync(AccessStatus.Rejected, "E1", Ct)).Single().LastError);

        // Core banking keeps failing on the leaver: the automatic attempts run out, then someone sends it again.
        options.Gateway.MaxAttempts = 2;
        gateway.FailFor = "E1";
        Ok(await a.ProcessAsync(Ct));
        Ok(await a.ProcessAsync(Ct));
        gateway.FailFor = null;
        Assert.Empty(Ok(await a.ProcessAsync(Ct)).Requests);
        var stuck = left.Raised.Single().Number;
        Assert.Equal(AccessStatus.Approved, Ok(await a.RetryAsync(stuck, Ct)).Status);
        Assert.Equal(1, Ok(await a.ProcessAsync(Ct)).Done);
        Assert.Equal("bnk.request_state", (await a.RetryAsync(stuck, Ct)).Error.Code);

        var choices = await new BankingChoicesService(staff, org, new Accounts(), gateway, user, clock, Options.Create(options)).GetAsync(Ct);
        Assert.Equal((true, 6, 3, 4), (choices.LinkOn, choices.Staff.Count, choices.Branches.Count, choices.Accounts.Count)); // departments are no branches
        Assert.False(choices.Staff.Single(s => s.Code == "E1").IsActive);
    }

    [Fact]
    public async Task Core_banking_gl_totals_post_one_journal_per_day()
    {
        var day = new DateOnly(2027, 3, 9);
        Assert.Equal("bnk.unbalanced", (await Gl.ImportAsync(new(day, [new("10100", 100, 0)]), Ct)).Error.Code);
        Assert.Equal("bnk.invalid", (await Gl.ImportAsync(new(day, [new("10100", 0, 0)]), Ct)).Error.Code);
        var batch = Ok(await Gl.ImportAsync(new(day, [
            new("10100", 500_000, 0, "Vault cash"), new("10150", 20_000, 5_000, "ATM cash"), new("20100", 0, 450_000, "Savings deposits"), new("40100", 0, 65_000, "Loan interest"),
        ]), Ct));
        Assert.Equal((520_000m, 520_000m, GlBatchStatus.Imported), (batch.Debit, batch.Credit, batch.Status));

        Assert.Equal("bnk.unmapped", (await Gl.PostAsync(day, Ct)).Error.Code);
        var s = Setup;
        Ok(await s.SetGlMapAsync(new("10100", "1110"), Ct));
        Ok(await s.SetGlMapAsync(new("10150", "1110"), Ct));
        Ok(await s.SetGlMapAsync(new("20100", "2100"), Ct));
        Ok(await s.SetGlMapAsync(new("40100", "4100"), Ct));
        Assert.Equal("bnk.not_found", (await s.SetGlMapAsync(new("40100", "9999"), Ct)).Error.Code); // no such ledger account
        var wrong = Ok(await s.SetGlMapAsync(new("40199", "4100"), Ct));
        Assert.True((await s.RemoveMapAsync<GlMap>(wrong.Id, Ct)).IsSuccess);
        Assert.Equal(4, (await s.GlMapsAsync(Ct)).Count);
        Ok(await Gl.ImportAsync(new(day.AddDays(1), [new("10100", 5, 0), new("99999", 0, 5)]), Ct)); // the wrong day: taken away again
        Assert.Equal([(day.AddDays(1), 1), (day, 0)], (await Gl.ListAsync(day, day.AddDays(1), Ct)).Select(d => (d.BusinessDate, d.Unmapped)));
        Assert.True((await Gl.RemoveAsync(day.AddDays(1), Ct)).IsSuccess);
        var posted = Ok(await Gl.PostAsync(day, Ct));
        Assert.NotNull(posted.JournalId);
        Assert.Equal("bnk.posted", (await Gl.RemoveAsync(day, Ct)).Error.Code);
        Assert.Equal((GlBatchStatus.Posted, 7L), (posted.Status, posted.JournalNumber));

        var cmd = posting.Posted.Single();
        Assert.Equal(("bnk", "bnk:gl:20270309", "CBS-20270309", day), (cmd.SourceModule, cmd.IdempotencyKey, cmd.Reference, cmd.EntryDate));
        Assert.Equal([("1110", 515_000m, 0m), ("2100", 0m, 450_000m), ("4100", 0m, 65_000m)], cmd.Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        Assert.Equal("bnk.posted", (await Gl.PostAsync(day, Ct)).Error.Code);

        var report = Ok(await new BankingReportSource(store, staff, clock).RunAsync("bnk.gl_batches", Args(("from", day), ("to", day)), Ct));
        Assert.Equal(new object?[] { day, 4, 520_000m, 520_000m, "Posted", 7L }, report.Rows.Single());
    }

    private sealed class Store : IBankingRepository, IBankingUnitOfWork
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

    private sealed class Accounts : IAccountList
    {
        public Task<IReadOnlyList<LedgerAccountInfo>> ListActiveAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(
            [new("1110", "Cash", "Asset", true), new("2100", "Deposits", "Liability", true), new("4100", "Interest", "Income", true), new("4200", "Fees", "Income", true)]);
    }

    private sealed class Staff : IStaffDirectory
    {
        public List<StaffInfo> People { get; } = [];

        public Task<IReadOnlyList<StaffInfo>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<StaffInfo>>([.. People]);
    }

    private sealed class Org : IOrganisation
    {
        private readonly List<OrgUnitInfo> units =
        [
            new("HQ", "Head office", "Company", null, true), new("NRB", "Nairobi", "Branch", "HQ", true), new("NRB-OPS", "Nairobi operations", "Department", "NRB", true),
            new("MSA", "Mombasa", "Branch", "HQ", true),
        ];

        public Task<OrgUnitInfo?> FindAsync(string code, CancellationToken cancellationToken) => Task.FromResult(units.FirstOrDefault(u => u.Code == code));

        public Task<IReadOnlyList<OrgUnitInfo>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OrgUnitInfo>>(units);

        public Task<IReadOnlyList<string>> WithDescendantsAsync(string code, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>([code]);
    }

    private sealed class Gateway : ICoreBankingGateway
    {
        public bool On { get; set; }

        public string? FailFor { get; set; }

        public List<CoreAccessCommand> Sent { get; } = [];

        public bool Enabled => On;

        public Task<Result<string>> ApplyAsync(CoreAccessCommand command, CancellationToken cancellationToken)
        {
            Sent.Add(command);
            return Task.FromResult(command.StaffCode == FailFor
                ? Result<string>.Failure(Error.Rule("cbs.timeout", "Core banking did not answer."))
                : Result<string>.Success(command.CoreUserId ?? $"SIM-{command.StaffCode}"));
        }
    }

    private sealed class Posting : IPostingService
    {
        public List<PostJournalCommand> Posted { get; } = [];

        public Task<Result<PostedJournal>> PostAsync(PostJournalCommand command, CancellationToken cancellationToken)
        {
            Posted.Add(command);
            return Task.FromResult(Result<PostedJournal>.Success(new(Guid.NewGuid(), 7)));
        }

        public Task<Result<PostedJournal>> PostByRuleAsync(PostByRuleCommand command, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class User : ICurrentUser
    {
        public string Name { get; set; } = string.Empty;

        public string? UserName => Name;

        public bool HasPermission(string permission) => true;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 3, 10, 8, 0, 0, TimeSpan.Zero);
    }
}
