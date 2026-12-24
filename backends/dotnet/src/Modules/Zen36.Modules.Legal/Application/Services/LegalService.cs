using System.Globalization;
using Microsoft.Extensions.Options;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Legal.Application.Dtos;
using Zen36.Modules.Legal.Application.Interfaces;
using Zen36.Modules.Legal.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Legal.Application.Services;

/// <summary>
/// Contracts register, cases, compliance obligations and legal fees. Fees become AP bills through
/// <see cref="IPayablesService"/> (reference = FEE number, found again after a lost save), so finance approves and pays them.
/// </summary>
// Not yet: reminder e-mails/notifications, contract templates and clause library, matter budgets, court calendar sync.
public sealed class LegalService(
    ILegalRepository store,
    IPayablesService payables,
    IChartOfAccounts chart,
    ILegalUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<LegalOptions> options) : ILegalService
{
    public const string SourceModule = "legal";

    private bool SeesContracts => currentUser.HasPermission("legal.contracts.view");

    private bool SeesCases => currentUser.HasPermission("legal.cases.view");

    private DateOnly Today => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    public async Task<IReadOnlyList<ContractDto>> ListContractsAsync(CancellationToken cancellationToken) =>
        (await store.ListContractsAsync(cancellationToken)).Select(c => c.ToDto(Today)).ToList();

    public async Task<Result<ContractDto>> GetContractAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetContractAsync(id, false, cancellationToken) is { } c ? c.ToDto(Today) : LegalErrors.ContractNotFound(id);

    public Task<Result<ContractDto>> CreateContractAsync(CreateContractRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ContractDto>(async ct =>
        {
            var number = $"LC-{await unitOfWork.NextNumberAsync("LC", ct):D6}";
            var created = LegalContract.Create(
                number, r.Title, r.Counterparty, r.ContractType, r.Owner, r.Value, r.CurrencyCode, r.StartDate, r.EndDate, r.NoticeDays, r.AutoRenew, r.RenewalTermMonths);
            if (created.IsFailure)
            {
                return created.Error;
            }

            created.Value.ApplyApprovalPolicy(approvals, LegalContract.RecordType, currentUser, clock.UtcNow);
            store.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return created.Value.ToDto(Today);
        }, cancellationToken);

    public Task<Result<ContractDto>> CorrectContractAsync(Guid id, CreateContractRequest r, CancellationToken cancellationToken) =>
        WithContractAsync(
            id, c => c.Correct(r.Title, r.Counterparty, r.ContractType, r.Owner, r.Value, r.CurrencyCode, r.StartDate, r.EndDate, r.NoticeDays, r.AutoRenew, r.RenewalTermMonths),
            cancellationToken);

    public Task<Result<ContractDto>> ApproveContractAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithContractAsync(id, c => c.Approve(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<ContractDto>> RejectContractAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithContractAsync(id, c => c.Reject(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<ContractDto>> RenewContractAsync(Guid id, RenewContractRequest request, CancellationToken cancellationToken) =>
        WithContractAsync(id, c => c.Renew(Today, request.NewEndDate, request.Note), cancellationToken);

    public Task<Result<ContractDto>> TerminateContractAsync(Guid id, TerminateContractRequest request, CancellationToken cancellationToken) =>
        WithContractAsync(id, c => c.Terminate(Today, request.TerminatedOn, request.Reason), cancellationToken);

    public async Task<IReadOnlyList<CaseDto>> ListCasesAsync(bool openOnly, CancellationToken cancellationToken)
    {
        var fees = (await store.ListFeesAsync(null, null, cancellationToken)).Where(f => f.CaseId is not null).GroupBy(f => f.CaseId!.Value).ToDictionary(g => g.Key, g => g.Sum(f => f.Amount));
        return (await store.ListCasesAsync(openOnly, cancellationToken)).Select(c => c.ToDto(fees.GetValueOrDefault(c.Id))).ToList();
    }

    public async Task<Result<CaseDto>> GetCaseAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetCaseAsync(id, false, cancellationToken) is { } c ? c.ToDto(await FeesForCaseAsync(id, cancellationToken)) : LegalErrors.CaseNotFound(id);

    public Task<Result<CaseDto>> CreateCaseAsync(CreateCaseRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<CaseDto>(async ct =>
        {
            var number = $"CASE-{await unitOfWork.NextNumberAsync("CASE", ct):D6}";
            var created = LegalCase.Create(number, r.Title, r.CaseType, r.Forum, r.CourtReference, r.OpposingParty, r.OurRole, r.Counsel, r.Exposure, r.OpenedOn);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return created.Value.ToDto(0m);
        }, cancellationToken);

    public Task<Result<CaseDto>> UpdateCaseAsync(Guid id, CreateCaseRequest r, CancellationToken cancellationToken) =>
        WithCaseAsync(id, c => c.Change(r.Title, r.CaseType, r.Forum, r.CourtReference, r.OpposingParty, r.OurRole, r.Counsel, r.Exposure, r.OpenedOn), cancellationToken);

    public Task<Result<CaseDto>> AddCaseEventAsync(Guid id, AddCaseEventRequest r, CancellationToken cancellationToken) =>
        WithCaseAsync(id, c => c.AddEvent(r.EventDate, r.Description, r.NextActionOn, r.NextAction), cancellationToken);

    public Task<Result<CaseDto>> CloseCaseAsync(Guid id, CloseCaseRequest r, CancellationToken cancellationToken) =>
        WithCaseAsync(id, c => c.Close(r.ClosedOn, r.Outcome), cancellationToken);

    public async Task<IReadOnlyList<ObligationDto>> ListObligationsAsync(CancellationToken cancellationToken) =>
        (await store.ListObligationsAsync(cancellationToken)).Select(o => o.ToDto()).ToList();

    public Task<Result<ObligationDto>> CreateObligationAsync(CreateObligationRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ObligationDto>(async ct =>
        {
            var number = $"OBL-{await unitOfWork.NextNumberAsync("OBL", ct):D6}";
            var created = Obligation.Create(number, r.Title, r.Authority, r.Owner, r.Frequency, r.FirstDueDate);
            if (created.IsFailure)
            {
                return created.Error;
            }

            store.Add(created.Value);
            await unitOfWork.SaveChangesAsync(ct);
            return created.Value.ToDto();
        }, cancellationToken);

    public Task<Result<ObligationDto>> UpdateObligationAsync(Guid id, UpdateObligationRequest r, CancellationToken cancellationToken) =>
        WithObligationAsync(id, o => o.Change(r.Title, r.Authority, r.Owner, r.Frequency, r.NextDueDate), cancellationToken);

    public Task<Result<ObligationDto>> CompleteObligationAsync(Guid id, CompleteObligationRequest r, CancellationToken cancellationToken) =>
        WithObligationAsync(id, o => o.Complete(r.CompletedOn, r.Note, r.EvidenceReference), cancellationToken);

    private Task<Result<ObligationDto>> WithObligationAsync(Guid id, Func<Obligation, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ObligationDto>(async ct =>
        {
            await unitOfWork.LockAsync<Obligation>([id], ct);
            var obligation = await store.GetObligationAsync(id, true, ct);
            if (obligation is null)
            {
                return LegalErrors.ObligationNotFound(id);
            }

            var done = change(obligation);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return obligation.ToDto();
        }, cancellationToken);

    public async Task<IReadOnlyList<LegalFeeDto>> ListFeesAsync(Guid? caseId, Guid? contractId, CancellationToken cancellationToken) =>
        (await store.ListFeesAsync(caseId, contractId, cancellationToken)).Where(f => f.CaseId is null ? SeesContracts : SeesCases).Select(f => f.ToDto()).ToList();

    public async Task<Result<LegalFeeDto>> CreateFeeAsync(CreateLegalFeeRequest r, CancellationToken cancellationToken)
    {
        if (r.CaseId is { } caseId && await store.GetCaseAsync(caseId, false, cancellationToken) is null)
        {
            return LegalErrors.CaseNotFound(caseId);
        }

        if (r.ContractId is { } contractId && await store.GetContractAsync(contractId, false, cancellationToken) is null)
        {
            return LegalErrors.ContractNotFound(contractId);
        }

        var supplierCode = (r.SupplierCode ?? string.Empty).Trim().ToUpperInvariant();
        if (await payables.GetSupplierAsync(supplierCode, cancellationToken) is not { IsActive: true } supplier)
        {
            return LegalErrors.SupplierNotFound(supplierCode);
        }

        var account = string.IsNullOrWhiteSpace(r.ExpenseAccountCode) ? options.CurrentValue.FeesExpenseAccountCode?.Trim() : r.ExpenseAccountCode.Trim();
        if (string.IsNullOrEmpty(account))
        {
            return LegalErrors.FeesAccountNotSet;
        }

        if ((await chart.GetAsync([account], cancellationToken)).FirstOrDefault() is not { IsActive: true, Type: "Expense" })
        {
            return LegalErrors.AccountInvalid(account);
        }

        return await unitOfWork.InTransactionAsync<LegalFeeDto>(async ct =>
        {
            var number = $"FEE-{await unitOfWork.NextNumberAsync("FEE", ct):D6}";
            var created = LegalFee.Create(number, r.CaseId, r.ContractId, supplier.Code, r.SupplierInvoiceNumber, r.InvoiceDate, r.Description, r.Amount, account, r.TaxCode);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var fee = created.Value;

            // A bill for this lawyer's invoice may exist: ours, if our last save was lost (same FEE number, since the
            // counter rolled back with it), or someone else's (a real duplicate).
            var existing = await payables.FindBillAsync(fee.SupplierCode, fee.SupplierInvoiceNumber, ct);
            if (existing is not null)
            {
                if (existing.Reference != number)
                {
                    return LegalErrors.FeeDuplicate(fee.SupplierCode, fee.SupplierInvoiceNumber);
                }

                fee.LinkBill(existing.InvoiceId, existing.Number, existing.GrossTotal);
            }
            else
            {
                var bill = await payables.CreateBillAsync(
                    new CreateApBillCommand(
                        fee.SupplierCode, fee.SupplierInvoiceNumber, fee.InvoiceDate, number, $"Legal fee {number}",
                        [new ApBillLineInput(fee.Description, fee.ExpenseAccountCode, 1m, fee.Amount, fee.TaxCode)], SourceModule),
                    ct);
                if (bill.IsFailure)
                {
                    return bill.Error;
                }

                fee.LinkBill(bill.Value.InvoiceId, bill.Value.Number, bill.Value.GrossTotal);
            }

            store.Add(fee);
            await unitOfWork.SaveChangesAsync(ct);
            return fee.ToDto();
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<ReminderDto>> RemindersAsync(DateOnly? asOf, int? days, CancellationToken cancellationToken)
    {
        var today = asOf ?? Today;
        var horizon = today.AddDays(Math.Clamp(days ?? options.CurrentValue.ReminderDays, 0, 366));
        var reminders = new List<ReminderDto>();

        // Each kind only for who may see such records.
        foreach (var c in SeesContracts ? await store.ListContractsAsync(cancellationToken) : [])
        {
            // One that renews by itself stays until the renewal is recorded.
            var state = c.StateOn(today);
            if ((state == ContractState.Active || (state == ContractState.Expired && c.AutoRenew)) && c.NoticeDate is { } notice && notice <= horizon)
            {
                var end = c.EndDate?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
                var detail = state == ContractState.Expired ? $"Ended {end} and renews by itself: record the renewal"
                    : c.AutoRenew ? $"Renews automatically on {end} unless notice is given" : $"Ends {end}";
                reminders.Add(new ReminderDto(ReminderKind.ContractNotice, c.Id, c.Number, c.Title, notice, notice < today, detail));
            }
        }

        foreach (var o in await store.ListObligationsAsync(cancellationToken))
        {
            if (o.NextDueDate is { } due && due <= horizon)
            {
                reminders.Add(new ReminderDto(ReminderKind.Obligation, o.Id, o.Number, o.Title, due, due < today, o.Authority));
            }
        }

        foreach (var c in SeesCases ? await store.ListCasesAsync(true, cancellationToken) : [])
        {
            if (c.NextAction is { NextActionOn: { } on } next && on <= horizon)
            {
                reminders.Add(new ReminderDto(ReminderKind.CaseAction, c.Id, c.Number, c.Title, on, on < today, next.NextAction));
            }
        }

        return reminders.OrderBy(r => r.DueDate).ThenBy(r => r.Number, StringComparer.Ordinal).ToList();
    }

    private async Task<decimal> FeesForCaseAsync(Guid id, CancellationToken ct) => (await store.ListFeesAsync(id, null, ct)).Sum(f => f.Amount);

    private Task<Result<ContractDto>> WithContractAsync(Guid id, Func<LegalContract, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<ContractDto>(async ct =>
        {
            await unitOfWork.LockAsync<LegalContract>([id], ct);
            var contract = await store.GetContractAsync(id, true, ct);
            if (contract is null)
            {
                return LegalErrors.ContractNotFound(id);
            }

            var done = change(contract);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return contract.ToDto(Today);
        }, cancellationToken);

    private Task<Result<CaseDto>> WithCaseAsync(Guid id, Func<LegalCase, Result> change, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<CaseDto>(async ct =>
        {
            await unitOfWork.LockAsync<LegalCase>([id], ct);
            var legalCase = await store.GetCaseAsync(id, true, ct);
            if (legalCase is null)
            {
                return LegalErrors.CaseNotFound(id);
            }

            var done = change(legalCase);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return legalCase.ToDto(await FeesForCaseAsync(id, ct));
        }, cancellationToken);
}
