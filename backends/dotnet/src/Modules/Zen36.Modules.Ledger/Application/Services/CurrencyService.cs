using FluentValidation;
using Zen36.Modules.Ledger.Application.Dtos;
using Zen36.Modules.Ledger.Application.Interfaces;
using Zen36.Modules.Ledger.Application.Validators;
using Zen36.Modules.Ledger.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Application.Services;

public sealed class CurrencyService(
    ICurrencyRepository currencies,
    ILedgerUnitOfWork unitOfWork,
    IValidator<CreateCurrencyRequest> validator) : ICurrencyService
{
    public async Task<IReadOnlyList<CurrencyDto>> ListAsync(CancellationToken cancellationToken) =>
        (await currencies.ListAsync(cancellationToken)).Select(c => c.ToDto()).ToList();

    public async Task<Result<CurrencyDto>> CreateAsync(CreateCurrencyRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var created = Currency.Create(request.Code, request.Name, request.DecimalPlaces, request.IsBase);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var currency = created.Value;
        if (await currencies.CodeExistsAsync(currency.Code, cancellationToken))
        {
            return LedgerErrors.CurrencyCodeTaken(currency.Code);
        }

        if (currency.IsBase && await currencies.GetBaseAsync(cancellationToken) is not null)
        {
            return LedgerErrors.BaseCurrencyExists;
        }

        currencies.Add(currency);

        // A race on code or on a second base is caught by the unique indexes.
        return await unitOfWork.TrySaveChangesAsync(cancellationToken)
            ? currency.ToDto()
            : currency.IsBase ? LedgerErrors.BaseCurrencyExists : LedgerErrors.CurrencyCodeTaken(currency.Code);
    }

    public Task<Result<CurrencyDto>> ActivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, c => c.Activate(), cancellationToken);

    public Task<Result<CurrencyDto>> DeactivateAsync(string code, CancellationToken cancellationToken) =>
        ChangeAsync(code, c => c.Deactivate(), cancellationToken);

    private async Task<Result<CurrencyDto>> ChangeAsync(string code, Func<Currency, Result> change, CancellationToken cancellationToken)
    {
        var currency = await currencies.GetAsync(code.Trim().ToUpperInvariant(), true, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(code);
        }

        var changed = change(currency);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return currency.ToDto();
    }
}
