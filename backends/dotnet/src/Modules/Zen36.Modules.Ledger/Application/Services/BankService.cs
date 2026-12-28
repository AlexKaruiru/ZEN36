using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class BankService(
    IBankAccountRepository banks,
    IBankEntryRepository entries,
    IAccountRepository accounts,
    ICurrencyRepository currencies,
    IDocumentNumbers numbers,
    IPostingService posting,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IValidator<CreateBankAccountRequest> createAccountValidator,
    IValidator<UpdateBankAccountRequest> updateAccountValidator,
    IValidator<CreateBankEntryRequest> entryValidator) : IBankService
{
    public async Task<IReadOnlyList<BankAccountDto>> ListAccountsAsync(CancellationToken cancellationToken) =>
        (await banks.ListAsync(cancellationToken)).Select(b => b.ToDto()).ToList();

    public async Task<Result<BankAccountDto>> GetAccountAsync(string code, CancellationToken cancellationToken) =>
        await banks.GetAsync(Normalize(code), false, cancellationToken) is { } b ? b.ToDto() : LedgerErrors.BankNotFound(code);

    public async Task<Result<BankAccountDto>> CreateAccountAsync(CreateBankAccountRequest request, CancellationToken cancellationToken)
    {
        var validation = await createAccountValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var baseCurrency = await currencies.GetBaseAsync(cancellationToken);
        if (baseCurrency is null)
        {
            return LedgerErrors.BaseCurrencyMissing;
        }

        var created = BankAccount.Create(request.Code, request.Name, request.BankName, request.AccountNumberLast4, baseCurrency.Code, request.GlAccountCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var bank = created.Value;
        if (await banks.CodeExistsAsync(bank.Code, cancellationToken))
        {
            return LedgerErrors.BankCodeTaken(bank.Code);
        }

        if (await banks.GlInUseAsync(bank.GlAccountCode, cancellationToken))
        {
            return LedgerErrors.BankGlTaken(bank.GlAccountCode);
        }

        var gl = (await accounts.GetByCodesAsync([bank.GlAccountCode], cancellationToken)).FirstOrDefault();
        if (gl is null)
        {
            return LedgerErrors.AccountNotFound(bank.GlAccountCode);
        }

        if (!gl.IsActive)
        {
            return LedgerErrors.AccountInactive(gl.Code);
        }

        if (gl.Type != AccountType.Asset)
        {
            return LedgerErrors.AccountWrongType(gl.Code, nameof(AccountType.Asset));
        }

        banks.Add(bank);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? bank.ToDto() : LedgerErrors.BankCodeTaken(bank.Code);
    }

    public async Task<Result<BankAccountDto>> UpdateAccountAsync(string code, UpdateBankAccountRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateAccountValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await ChangeAccountAsync(code, b => b.Update(request.Name, request.BankName, request.AccountNumberLast4), cancellationToken);
    }

    public Task<Result<BankAccountDto>> ActivateAccountAsync(string code, CancellationToken cancellationToken) =>
        ChangeAccountAsync(code, b => b.Activate(), cancellationToken);

    public Task<Result<BankAccountDto>> DeactivateAccountAsync(string code, CancellationToken cancellationToken) =>
        ChangeAccountAsync(code, b => b.Deactivate(), cancellationToken);

    public async Task<IReadOnlyList<BankEntryDto>> ListEntriesAsync(string? bankAccountCode, CancellationToken cancellationToken) =>
        (await entries.ListAsync(bankAccountCode is null ? null : Normalize(bankAccountCode), cancellationToken)).Select(e => e.ToDto()).ToList();

    public async Task<Result<BankEntryDto>> GetEntryAsync(Guid id, CancellationToken cancellationToken) =>
        await entries.GetAsync(id, false, cancellationToken) is { } e ? e.ToDto() : LedgerErrors.BankEntryNotFound(id);

    public Task<Result<BankEntryDto>> CreateEntryAsync(CreateBankEntryRequest request, CancellationToken cancellationToken) =>
        SaveEntryAsync(null, request, cancellationToken);

    public Task<Result<BankEntryDto>> CorrectEntryAsync(Guid id, CreateBankEntryRequest request, CancellationToken cancellationToken) =>
        SaveEntryAsync(id, request, cancellationToken);

    /// <summary>A new one, or one that waits for approval corrected (<paramref name="correctId"/>): the same checks.</summary>
    private async Task<Result<BankEntryDto>> SaveEntryAsync(Guid? correctId, CreateBankEntryRequest request, CancellationToken cancellationToken)
    {
        var validation = await entryValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var bank = await banks.GetAsync(Normalize(request.BankAccountCode), false, cancellationToken);
        if (bank is null)
        {
            return LedgerErrors.BankNotFound(request.BankAccountCode);
        }

        BankAccount? toBank = null;
        if (request.Kind == BankEntryKind.Transfer && !string.IsNullOrWhiteSpace(request.ToBankAccountCode))
        {
            toBank = await banks.GetAsync(Normalize(request.ToBankAccountCode), false, cancellationToken);
            if (toBank is null)
            {
                return LedgerErrors.BankNotFound(request.ToBankAccountCode);
            }
        }

        var currency = await currencies.GetAsync(bank.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(bank.CurrencyCode);
        }

        return await unitOfWork.InTransactionAsync<BankEntryDto>(async ct =>
        {
            BankEntry? existing = null;
            if (correctId is { } id)
            {
                await unitOfWork.LockAsync<BankEntry>(id, ct);
                existing = await entries.GetAsync(id, true, ct);
                if (existing is null)
                {
                    return LedgerErrors.BankEntryNotFound(id);
                }
            }

            var number = existing?.Number ?? $"BNK-{await numbers.NextAsync("bank_entry", ct):D6}";
            var created = BankEntry.Create(
                number, bank, request.Kind, request.EntryDate, request.Amount, currency.DecimalPlaces,
                request.CounterAccountCode ?? string.Empty, toBank, request.Description, request.Reference);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var entry = existing ?? created.Value;
            if (existing is null)
            {
                entries.Add(entry);
            }
            else
            {
                var corrected = existing.Correct(created.Value);
                if (corrected.IsFailure)
                {
                    return corrected.Error;
                }

                await unitOfWork.SaveChangesAsync(ct); // before it can be approved by policy: content changes only while it waits
            }

            entry.ApplyApprovalPolicy(approvals, BankEntry.RecordType, currentUser, clock.UtcNow);
            if (entry.Status == ApprovalStatus.Approved)
            {
                var posted = await PostAsync(entry, bank, ct);
                return posted.IsFailure ? posted.Error : entry.ToDto();
            }

            await unitOfWork.SaveChangesAsync(ct);
            return entry.ToDto();
        }, cancellationToken);
    }

    public Task<Result<BankEntryDto>> ApproveEntryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<BankEntryDto>(async ct =>
        {
            await unitOfWork.LockAsync<BankEntry>(id, ct);
            var entry = await entries.GetAsync(id, true, ct);
            if (entry is null)
            {
                return LedgerErrors.BankEntryNotFound(id);
            }

            var approved = entry.Approve(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (approved.IsFailure)
            {
                return approved.Error;
            }

            var bank = await banks.GetAsync(entry.BankAccountCode, false, ct);
            if (bank is null)
            {
                return LedgerErrors.BankNotFound(entry.BankAccountCode);
            }

            var posted = await PostAsync(entry, bank, ct);
            return posted.IsFailure ? posted.Error : entry.ToDto();
        }, cancellationToken);

    public Task<Result<BankEntryDto>> RejectEntryAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<BankEntryDto>(async ct =>
        {
            await unitOfWork.LockAsync<BankEntry>(id, ct);
            var entry = await entries.GetAsync(id, true, ct);
            if (entry is null)
            {
                return LedgerErrors.BankEntryNotFound(id);
            }

            var rejected = entry.Reject(currentUser, request?.Remarks, clock.UtcNow, request?.ChangedAt);
            if (rejected.IsFailure)
            {
                return rejected.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return entry.ToDto();
        }, cancellationToken);

    private async Task<Result> PostAsync(BankEntry entry, BankAccount bank, CancellationToken ct)
    {
        var lines = entry.JournalLines(bank.GlAccountCode).Select(l => new PostingLine(l.Account, l.Debit, l.Credit, entry.Reference)).ToList();
        var journal = await posting.PostAsync(new PostJournalCommand(entry.EntryDate, entry.Number, entry.Description, lines, "fin"), ct);
        if (journal.IsFailure)
        {
            return journal.Error;
        }

        var marked = entry.MarkPosted(journal.Value.JournalId);
        if (marked.IsFailure)
        {
            return marked;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task<Result<BankAccountDto>> ChangeAccountAsync(string code, Func<BankAccount, Result> change, CancellationToken cancellationToken)
    {
        var bank = await banks.GetAsync(Normalize(code), true, cancellationToken);
        if (bank is null)
        {
            return LedgerErrors.BankNotFound(code);
        }

        var changed = change(bank);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return bank.ToDto();
    }

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
