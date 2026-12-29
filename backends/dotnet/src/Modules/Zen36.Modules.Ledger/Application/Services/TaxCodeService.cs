using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Application.Services;

// TODO(auth): approve/reject/return should also need a permission once roles exist.
public sealed class TaxCodeService(
    ITaxCodeRepository taxCodes,
    IAccountRepository accounts,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IValidator<CreateTaxCodeRequest> createValidator,
    IValidator<UpdateTaxCodeRequest> updateValidator) : ITaxCodeService, ITaxService, ITaxCodeList
{
    public async Task<IReadOnlyList<TaxCodeInfo>> ListUsableAsync(CancellationToken cancellationToken) =>
        (await taxCodes.ListAsync(cancellationToken)).Where(t => t.IsActive && t.Status == ApprovalStatus.Approved).Select(t => new TaxCodeInfo(t.Code, t.Name, t.Rate, t.OutputAccountCode is not null, t.InputAccountCode is not null)).ToList();

    public async Task<IReadOnlyList<TaxCodeDto>> ListAsync(CancellationToken cancellationToken) =>
        (await taxCodes.ListAsync(cancellationToken)).Select(t => t.ToDto()).ToList();

    public async Task<Result<TaxCodeDto>> GetAsync(string code, CancellationToken cancellationToken) =>
        await taxCodes.GetAsync(Normalize(code), false, cancellationToken) is { } tax ? tax.ToDto() : LedgerErrors.TaxCodeNotFound(code);

    public async Task<Result<TaxCodeDto>> CreateAsync(CreateTaxCodeRequest request, CancellationToken cancellationToken)
    {
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = TaxCode.Create(request.Code, request.Name, request.Rate, request.OutputAccountCode, request.InputAccountCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var tax = created.Value;
        if (await taxCodes.CodeExistsAsync(tax.Code, cancellationToken))
        {
            return LedgerErrors.TaxCodeTaken(tax.Code);
        }

        var accountsOk = await CheckAccountsAsync(tax, cancellationToken);
        if (accountsOk.IsFailure)
        {
            return accountsOk.Error;
        }

        tax.ApplyApprovalPolicy(approvals, TaxCode.RecordType, currentUser, clock.UtcNow);
        taxCodes.Add(tax);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? tax.ToDto() : LedgerErrors.TaxCodeTaken(tax.Code);
    }

    public async Task<Result<TaxCodeDto>> UpdateAsync(string code, UpdateTaxCodeRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await ChangeAsync(code, t => Then(t.Rename(request.Name), () => t.ApplyApprovalPolicy(approvals, TaxCode.RecordType, currentUser, clock.UtcNow)), cancellationToken);
    }

    public Task<Result<TaxCodeDto>> ApproveAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(code, t => t.Approve(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<TaxCodeDto>> RejectAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(code, t => t.Reject(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<TaxCodeDto>> ReturnAsync(string code, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(code, t => t.Return(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<TaxCodeDto>> ActivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, t => t.Activate(), cancellationToken);

    public Task<Result<TaxCodeDto>> DeactivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, t => t.Deactivate(), cancellationToken);

    public async Task<Result<TaxCalculationDto>> CalculateAsync(string code, CalculateTaxRequest request, CancellationToken cancellationToken)
    {
        var result = await CalculateAsync(code, request.Amount, request.Inclusive, cancellationToken);
        return result.IsFailure
            ? result.Error
            : new TaxCalculationDto(result.Value.TaxCode, result.Value.Rate, result.Value.Net, result.Value.Tax, result.Value.Gross);
    }

    public async Task<Result<TaxCalculation>> CalculateAsync(string taxCode, decimal amount, bool inclusive, CancellationToken cancellationToken)
    {
        var tax = await taxCodes.GetAsync(Normalize(taxCode), false, cancellationToken);
        if (tax is null)
        {
            return LedgerErrors.TaxCodeNotFound(taxCode);
        }

        var split = tax.Calculate(amount, inclusive);
        return split.IsFailure
            ? split.Error
            : new TaxCalculation(tax.Code, tax.Rate, split.Value.Net, split.Value.Tax, split.Value.Gross, tax.OutputAccountCode, tax.InputAccountCode);
    }

    private async Task<Result<TaxCodeDto>> ChangeAsync(string code, Func<TaxCode, Result> change, CancellationToken cancellationToken)
    {
        var tax = await taxCodes.GetAsync(Normalize(code), true, cancellationToken);
        if (tax is null)
        {
            return LedgerErrors.TaxCodeNotFound(code);
        }

        var changed = change(tax);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return tax.ToDto();
    }

    /// <summary>Output account must be a Liability (tax owed); input may be an Asset or a Liability (tax claimable).</summary>
    private async Task<Result> CheckAccountsAsync(TaxCode tax, CancellationToken cancellationToken)
    {
        var wanted = new[] { (tax.OutputAccountCode, "output"), (tax.InputAccountCode, "input") }.Where(x => x.Item1 is not null).ToList();
        var found = (await accounts.GetByCodesAsync(wanted.Select(x => x.Item1!).Distinct().ToList(), cancellationToken)).ToDictionary(a => a.Code);
        foreach (var (accountCode, role) in wanted)
        {
            if (!found.TryGetValue(accountCode!, out var account))
            {
                return LedgerErrors.AccountNotFound(accountCode!);
            }

            if (!account.IsActive)
            {
                return LedgerErrors.AccountInactive(accountCode!);
            }

            var typeOk = role == "output"
                ? account.Type == AccountType.Liability
                : account.Type is AccountType.Asset or AccountType.Liability;
            if (!typeOk)
            {
                return LedgerErrors.TaxAccountWrongType(accountCode!, role);
            }
        }

        return Result.Success();
    }

    private static Result Then(Result result, Action next)
    {
        if (result.IsSuccess)
        {
            next();
        }

        return result;
    }

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
