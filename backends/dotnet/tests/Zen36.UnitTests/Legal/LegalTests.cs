using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Legal;
using Zen36.Modules.Legal.Application.Dtos;
using Zen36.Modules.Legal.Application.Interfaces;
using Zen36.Modules.Legal.Application.Services;
using Zen36.Modules.Legal.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Legal;

/// <summary>Contracts, cases, obligations, fees (to AP) and reminders with in-memory fakes. Real SQL and triggers need PostgreSQL (see TEST_LOG).</summary>
public sealed class LegalTests
{
    private readonly Store store = new();
    private readonly FakeLedger ledger = new();
    private readonly Policy policy = new();
    private readonly Clock clock = new();
    private readonly Options options = new();

    private static CancellationToken Ct => CancellationToken.None;

    private LegalService Service => As("legal1");

    private LegalService As(string user, params string[] without) => new(store, ledger, ledger, store, new User(user, without), clock, policy, options);

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private static CreateContractRequest Lease(bool autoRenew = true) =>
        new("Branch lease", "Mali Properties", "Lease", "Admin", 1_200_000m, "kes", new(2026, 1, 1), new(2027, 6, 30), 90, autoRenew, autoRenew ? 12 : null);

    [Fact]
    public async Task Contract_needs_approval_then_renews_by_term_and_terminates()
    {
        policy.Required = true;
        var c = Ok(await Service.CreateContractAsync(Lease(), Ct));
        Assert.Equal(("LC-000001", ContractState.PendingApproval, "KES"), (c.Number, c.State, c.CurrencyCode));
        Assert.Equal(new DateOnly(2027, 4, 1), c.NoticeDate);
        Assert.Equal("legal.contract_not_active", (await Service.RenewContractAsync(c.Id, new(null, null), Ct)).Error.Code);

        Assert.Equal(ContractState.Active, Ok(await Service.ApproveContractAsync(c.Id, null, Ct)).State);
        var renewed = Ok(await Service.RenewContractAsync(c.Id, new(null, "Renewed per clause 4"), Ct));
        Assert.Equal(new DateOnly(2028, 6, 30), renewed.EndDate);
        Assert.Equal(new DateOnly(2027, 6, 30), Assert.Single(renewed.Renewals).PreviousEndDate);
        Assert.Equal("legal.renewal_invalid", (await Service.RenewContractAsync(c.Id, new(new(2028, 1, 1), null), Ct)).Error.Code);

        var ended = Ok(await Service.TerminateContractAsync(c.Id, new(new(2027, 5, 31), "Branch relocated"), Ct));
        Assert.Equal(ContractState.Terminated, ended.State);
        Assert.Equal("legal.contract_not_active", (await Service.TerminateContractAsync(c.Id, new(new(2027, 6, 1), "again"), Ct)).Error.Code);

        Assert.Equal("legal.contract_terms_invalid", (await Service.CreateContractAsync(Lease() with { EndDate = null }, Ct)).Error.Code);
        Assert.Equal("legal.dates_invalid", (await Service.CreateContractAsync(Lease() with { EndDate = new(2025, 1, 1) }, Ct)).Error.Code);
        Assert.Single(store.Contracts); // failed creates leave nothing
    }

    [Fact]
    public async Task Details_can_be_corrected_while_that_makes_sense()
    {
        policy.Required = true;
        var c = Ok(await Service.CreateContractAsync(Lease(), Ct));
        var corrected = Ok(await Service.CorrectContractAsync(c.Id, Lease(false) with { Title = "Shop lease", StartDate = new(2026, 2, 1), EndDate = new(2027, 1, 31) }, Ct));
        Assert.Equal(("Shop lease", new DateOnly(2027, 1, 31), ContractState.PendingApproval), (corrected.Title, corrected.EndDate!.Value, corrected.State));
        Assert.Equal("legal.dates_invalid", (await Service.CorrectContractAsync(c.Id, Lease() with { EndDate = new(2020, 1, 1) }, Ct)).Error.Code);
        Ok(await Service.ApproveContractAsync(c.Id, null, Ct));
        Assert.Equal("legal.contract_decided", (await Service.CorrectContractAsync(c.Id, Lease(), Ct)).Error.Code);

        CreateCaseRequest dispute = new("Dispute", null, null, null, null, CaseRole.Defendant, null, null, new(2027, 1, 10));
        var legalCase = Ok(await Service.CreateCaseAsync(dispute, Ct));
        Assert.Equal("Kamau & Co", Ok(await Service.UpdateCaseAsync(legalCase.Id, dispute with { Counsel = "Kamau & Co" }, Ct)).Counsel);
        Ok(await Service.CloseCaseAsync(legalCase.Id, new(new(2027, 4, 9), "Settled"), Ct));
        Assert.Equal("legal.case_closed", (await Service.UpdateCaseAsync(legalCase.Id, dispute, Ct)).Error.Code);

        var once = Ok(await Service.CreateObligationAsync(new("Licence", null, null, ObligationFrequency.OneOff, new(2027, 5, 1)), Ct));
        Assert.Equal(new DateOnly(2027, 6, 1), Ok(await Service.UpdateObligationAsync(once.Id, new("Licence", "County", null, ObligationFrequency.OneOff, new(2027, 6, 1)), Ct)).NextDueDate);
        Ok(await Service.CompleteObligationAsync(once.Id, new(new(2027, 4, 9), null, null), Ct));
        Assert.Equal("legal.obligation_done", (await Service.UpdateObligationAsync(once.Id, new("Licence", null, null, ObligationFrequency.OneOff, new(2027, 6, 1)), Ct)).Error.Code);
    }

    [Fact]
    public async Task Reminders_and_fees_show_only_the_records_the_user_may_see()
    {
        var contract = Ok(await Service.CreateContractAsync(Lease() with { EndDate = new(2027, 3, 31) }, Ct)); // ended, renews by itself
        var legalCase = Ok(await Service.CreateCaseAsync(new("Dispute", null, null, null, null, CaseRole.Defendant, null, null, new(2027, 1, 10)), Ct));
        Ok(await Service.AddCaseEventAsync(legalCase.Id, new(new(2027, 3, 1), "Mention", new(2027, 4, 20), "Hearing"), Ct));
        Ok(await Service.CreateFeeAsync(new(legalCase.Id, null, "ACME", "I1", new(2027, 4, 5), "x", 1m, null, null), Ct));
        Ok(await Service.CreateFeeAsync(new(null, contract.Id, "ACME", "I2", new(2027, 4, 5), "x", 1m, null, null), Ct));

        Assert.Equal(["LC-000001", "CASE-000001"], (await Service.RemindersAsync(null, 30, Ct)).Select(r => r.Number));
        var noCases = As("clerk", "legal.cases.view");
        Assert.Contains("record the renewal", Assert.Single(await noCases.RemindersAsync(null, 30, Ct)).Detail, StringComparison.Ordinal);
        Assert.Equal(contract.Id, Assert.Single(await noCases.ListFeesAsync(null, null, Ct)).ContractId);
        Assert.Equal(legalCase.Id, Assert.Single(await As("clerk", "legal.contracts.view").ListFeesAsync(null, null, Ct)).CaseId);
    }

    [Fact]
    public async Task Recurring_obligation_rolls_forward_and_one_off_completes_once()
    {
        var monthly = Ok(await Service.CreateObligationAsync(new("Monthly prudential return", "Central Bank", "Compliance", ObligationFrequency.Monthly, new(2027, 4, 15)), Ct));
        var done = Ok(await Service.CompleteObligationAsync(monthly.Id, new(new(2027, 4, 20), "Filed late, portal down", "CBK-RCPT-881"), Ct));
        Assert.Equal(new DateOnly(2027, 5, 15), done.NextDueDate);
        Assert.True(Assert.Single(done.Completions).Late);

        var once = Ok(await Service.CreateObligationAsync(new("Data protection registration", "ODPC", null, ObligationFrequency.OneOff, new(2027, 5, 1)), Ct));
        Assert.Null(Ok(await Service.CompleteObligationAsync(once.Id, new(new(2027, 4, 30), null, null), Ct)).NextDueDate);
        Assert.Equal("legal.obligation_done", (await Service.CompleteObligationAsync(once.Id, new(new(2027, 5, 1), null, null), Ct)).Error.Code);
    }

    [Fact]
    public async Task Case_events_feed_reminders_and_a_closed_case_is_locked()
    {
        var c = Ok(await Service.CreateCaseAsync(new("Ochieng v Bank", "Employment", "ELRC Nairobi", "ELRC 12/2027", "J. Ochieng", CaseRole.Defendant, "Kamau & Co", 3_500_000m, new(2027, 2, 1)), Ct));
        Ok(await Service.AddCaseEventAsync(c.Id, new(new(2027, 3, 1), "Mention", new(2027, 4, 20), "File witness statements"), Ct));
        Assert.Equal("legal.dates_invalid", (await Service.AddCaseEventAsync(c.Id, new(new(2027, 4, 1), "x", new(2027, 3, 1), null), Ct)).Error.Code);

        policy.Required = false;
        Ok(await Service.CreateContractAsync(Lease(), Ct)); // notice 2027-04-01: already overdue on 2027-04-10
        Ok(await Service.CreateContractAsync(Lease(false) with { Title = "Far away", EndDate = new(2029, 1, 1) }, Ct));
        Ok(await Service.CreateObligationAsync(new("Annual returns", "Registrar", null, ObligationFrequency.Annually, new(2027, 5, 5)), Ct));

        var reminders = await Service.RemindersAsync(null, 30, Ct);
        Assert.Equal(
            [(ReminderKind.ContractNotice, true), (ReminderKind.CaseAction, false), (ReminderKind.Obligation, false)],
            reminders.Select(r => (r.Kind, r.Overdue)).ToList());
        Assert.Equal("File witness statements", reminders[1].Detail);
        Assert.Equal(2, (await Service.RemindersAsync(null, 15, Ct)).Count); // obligation on 05-05 is outside

        var closed = Ok(await Service.CloseCaseAsync(c.Id, new(new(2027, 4, 9), "Settled out of court"), Ct));
        Assert.Equal("Settled out of court", closed.Outcome);
        Assert.Equal("legal.case_closed", (await Service.AddCaseEventAsync(c.Id, new(new(2027, 4, 10), "late", null, null), Ct)).Error.Code);
        Assert.DoesNotContain(await Service.RemindersAsync(null, 30, Ct), r => r.Kind == ReminderKind.CaseAction);
        Assert.Empty(await Service.ListCasesAsync(true, Ct));
    }

    [Fact]
    public async Task Legal_fee_becomes_an_AP_bill_and_relinks_after_a_lost_save()
    {
        var c = Ok(await Service.CreateCaseAsync(new("Tax appeal", null, "TAT", null, "KRA", CaseRole.Plaintiff, null, null, new(2027, 1, 10)), Ct));

        var fee = Ok(await Service.CreateFeeAsync(new(c.Id, null, "acme", "INV-77", new(2027, 4, 5), "Drafting appeal", 150_000m, null, "VAT16"), Ct));
        Assert.Equal(("FEE-000001", "BILL-000001", "6400"), (fee.Number, fee.BillNumber, fee.ExpenseAccountCode));
        var bill = Assert.Single(ledger.Bills);
        Assert.Equal(("ACME", "INV-77", "FEE-000001", "legal"), (bill.SupplierCode, bill.SupplierInvoiceNumber, bill.Reference, bill.SourceModule));
        Assert.Equal(150_000m, Ok(await Service.GetCaseAsync(c.Id, Ct)).FeesTotal);

        // Same lawyer invoice already billed by someone else → duplicate; by our own lost save → relinked, no second bill.
        ledger.Existing = new ExistingApBill(Guid.CreateVersion7(), "BILL-000009", "PO-000003", 10m, false);
        Assert.Equal("legal.fee_duplicate", (await Service.CreateFeeAsync(new(c.Id, null, "ACME", "INV-77", new(2027, 4, 5), "x", 1m, null, null), Ct)).Error.Code);
        ledger.Existing = ledger.Existing with { Reference = "FEE-000002" };
        Assert.Equal("BILL-000009", Ok(await Service.CreateFeeAsync(new(c.Id, null, "ACME", "INV-78", new(2027, 4, 5), "Hearing", 20_000m, null, null), Ct)).BillNumber);
        Assert.Single(ledger.Bills);
        ledger.Existing = null;

        Assert.Equal("legal.fee_target_required", (await Service.CreateFeeAsync(new(null, null, "ACME", "I", new(2027, 4, 5), "x", 1m, null, null), Ct)).Error.Code);
        Assert.Equal("legal.supplier_not_found", (await Service.CreateFeeAsync(new(c.Id, null, "NOPE", "I", new(2027, 4, 5), "x", 1m, null, null), Ct)).Error.Code);
        Assert.Equal("legal.account_invalid", (await Service.CreateFeeAsync(new(c.Id, null, "ACME", "I", new(2027, 4, 5), "x", 1m, "1100", null), Ct)).Error.Code);
        options.CurrentValue.FeesExpenseAccountCode = "";
        Assert.Equal(LegalErrors.FeesAccountNotSet, (await Service.CreateFeeAsync(new(c.Id, null, "ACME", "I", new(2027, 4, 5), "x", 1m, null, null), Ct)).Error);
        Assert.Equal(2, store.Fees.Count);
    }

    private sealed class Store : ILegalRepository, ILegalUnitOfWork
    {
        private readonly Dictionary<string, long> counters = [];

        public List<LegalContract> Contracts { get; } = [];

        public List<LegalCase> Cases { get; } = [];

        public List<Obligation> Obligations { get; } = [];

        public List<LegalFee> Fees { get; } = [];

        public Task<IReadOnlyList<LegalContract>> ListContractsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<LegalContract>>(Contracts);

        public Task<LegalContract?> GetContractAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Contracts.SingleOrDefault(c => c.Id == id));

        public void Add(LegalContract contract) => Contracts.Add(contract);

        public Task<IReadOnlyList<LegalCase>> ListCasesAsync(bool openOnly, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LegalCase>>(Cases.Where(c => !openOnly || c.IsOpen).ToList());

        public Task<LegalCase?> GetCaseAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Cases.SingleOrDefault(c => c.Id == id));

        public void Add(LegalCase legalCase) => Cases.Add(legalCase);

        public Task<IReadOnlyList<Obligation>> ListObligationsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Obligation>>(Obligations);

        public Task<Obligation?> GetObligationAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Obligations.SingleOrDefault(o => o.Id == id));

        public void Add(Obligation obligation) => Obligations.Add(obligation);

        public Task<IReadOnlyList<LegalFee>> ListFeesAsync(Guid? caseId, Guid? contractId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LegalFee>>(Fees.Where(f => (caseId == null || f.CaseId == caseId) && (contractId == null || f.ContractId == contractId)).ToList());

        public void Add(LegalFee fee) => Fees.Add(fee);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken)
        {
            var saved = new Dictionary<string, long>(counters);
            var sizes = (Contracts.Count, Cases.Count, Obligations.Count, Fees.Count);
            var result = await work(cancellationToken);
            if (result.IsFailure)
            {
                counters.Clear();
                foreach (var (k, v) in saved)
                {
                    counters[k] = v;
                }

                Contracts.RemoveRange(sizes.Item1, Contracts.Count - sizes.Item1);
                Cases.RemoveRange(sizes.Item2, Cases.Count - sizes.Item2);
                Obligations.RemoveRange(sizes.Item3, Obligations.Count - sizes.Item3);
                Fees.RemoveRange(sizes.Item4, Fees.Count - sizes.Item4);
            }

            return result;
        }

        public Task<long> NextNumberAsync(string series, CancellationToken cancellationToken) =>
            Task.FromResult(counters[series] = counters.GetValueOrDefault(series) + 1);

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;
    }

    private sealed class FakeLedger : IPayablesService, IChartOfAccounts
    {
        public List<CreateApBillCommand> Bills { get; } = [];

        public ExistingApBill? Existing { get; set; }

        public Task<Result<ApBillCreated>> CreateBillAsync(CreateApBillCommand command, CancellationToken cancellationToken)
        {
            Bills.Add(command);
            return Task.FromResult<Result<ApBillCreated>>(new ApBillCreated(Guid.CreateVersion7(), $"BILL-{Bills.Count:D6}", command.Lines.Sum(l => l.UnitPrice), false));
        }

        public Task<SupplierInfo?> GetSupplierAsync(string supplierCode, CancellationToken cancellationToken) =>
            Task.FromResult(supplierCode == "ACME" ? new SupplierInfo("ACME", "Acme Advocates", "KES", true, true) : null);

        public Task<ExistingApBill?> FindBillAsync(string supplierCode, string supplierInvoiceNumber, CancellationToken cancellationToken) => Task.FromResult(Existing);

        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(codes.Select(c => new LedgerAccountInfo(c, c, c[0] == '6' ? "Expense" : "Asset", true)).ToList());
    }

    private sealed class Policy : IApprovalPolicy
    {
        public bool Required { get; set; }

        public bool IsRequired(string recordType) => Required;
    }

    private sealed class User(string name, string[] without) : ICurrentUser
    {
        public string? UserName => name;

        public bool HasPermission(string permission) => !without.Contains(permission);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 4, 10, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Options : IOptionsMonitor<LegalOptions>
    {
        public LegalOptions CurrentValue { get; } = new() { FeesExpenseAccountCode = "6400" };

        public LegalOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<LegalOptions, string?> listener) => null;
    }
}
