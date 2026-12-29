using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

public sealed class SupplierService(
    ISupplierRepository suppliers,
    ICurrencyRepository currencies,
    IAccountRepository accounts,
    ILedgerUnitOfWork unitOfWork,
    IValidator<CreateSupplierRequest> createValidator,
    IValidator<UpdateSupplierRequest> updateValidator) : ISupplierService, Contracts.ISupplierList
{
    public async Task<IReadOnlyList<Contracts.SupplierName>> ListActiveAsync(CancellationToken cancellationToken) =>
        [.. (await ListNamesAsync(cancellationToken)).Where(s => s.IsActive)];

    public async Task<IReadOnlyList<Contracts.SupplierName>> ListNamesAsync(CancellationToken cancellationToken) =>
        [.. (await suppliers.ListAsync(cancellationToken)).Select(s => new Contracts.SupplierName(s.Code, s.Name, s.IsActive, s.CurrencyCode))];

    public async Task<IReadOnlyList<SupplierDto>> ListAsync(CancellationToken cancellationToken) =>
        (await suppliers.ListAsync(cancellationToken)).Select(c => c.ToDto()).ToList();

    public async Task<Result<SupplierDto>> GetAsync(string code, CancellationToken cancellationToken) =>
        await suppliers.GetAsync(Normalize(code), false, cancellationToken) is { } c ? c.ToDto() : LedgerErrors.SupplierNotFound(code);

    public Task<Result<ImportResult>> ImportAsync(ImportRequest<CreateSupplierRequest> request, CancellationToken cancellationToken) =>
        RowImport.RunAsync(unitOfWork, request, CreateAsync, cancellationToken);

    public async Task<Result<SupplierDto>> CreateAsync(CreateSupplierRequest request, CancellationToken cancellationToken)
    {
        var validation = await createValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = Supplier.Create(request.Code, request.Name, request.CurrencyCode, request.PayableAccountCode, request.PaymentTermsDays, request.TaxNumber, request.Email);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var supplier = created.Value;
        if (await suppliers.CodeExistsAsync(supplier.Code, cancellationToken))
        {
            return LedgerErrors.SupplierCodeTaken(supplier.Code);
        }

        var currency = await currencies.GetAsync(supplier.CurrencyCode, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(supplier.CurrencyCode);
        }

        if (!currency.IsActive)
        {
            return LedgerErrors.CurrencyInactive(currency.Code);
        }

        var account = (await accounts.GetByCodesAsync([supplier.PayableAccountCode], cancellationToken)).FirstOrDefault();
        if (account is null)
        {
            return LedgerErrors.AccountNotFound(supplier.PayableAccountCode);
        }

        if (!account.IsActive)
        {
            return LedgerErrors.AccountInactive(account.Code);
        }

        if (account.Type != AccountType.Liability)
        {
            return LedgerErrors.AccountWrongType(account.Code, nameof(AccountType.Liability));
        }

        suppliers.Add(supplier);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? supplier.ToDto() : LedgerErrors.SupplierCodeTaken(supplier.Code);
    }

    public async Task<Result<SupplierDto>> UpdateAsync(string code, UpdateSupplierRequest request, CancellationToken cancellationToken)
    {
        var validation = await updateValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await ChangeAsync(code, c => c.Update(request.Name, request.PaymentTermsDays, request.TaxNumber, request.Email), cancellationToken);
    }

    public Task<Result<SupplierDto>> ActivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, c => c.Activate(), cancellationToken);

    public Task<Result<SupplierDto>> DeactivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, c => c.Deactivate(), cancellationToken);

    private async Task<Result<SupplierDto>> ChangeAsync(string code, Func<Supplier, Result> change, CancellationToken cancellationToken)
    {
        var supplier = await suppliers.GetAsync(Normalize(code), true, cancellationToken);
        if (supplier is null)
        {
            return LedgerErrors.SupplierNotFound(code);
        }

        var changed = change(supplier);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return supplier.ToDto();
    }

    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
