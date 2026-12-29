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
public sealed class ExchangeRateService(
    IExchangeRateRepository rates,
    ICurrencyRepository currencies,
    ILedgerUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IValidator<CreateExchangeRateRequest> validator) : IExchangeRateAdminService, IExchangeRateService, IBaseCurrency
{
    public async Task<IReadOnlyList<ExchangeRateDto>> ListAsync(string? currencyCode, DateOnly? from, DateOnly? to, CancellationToken cancellationToken) =>
        (await rates.ListAsync(currencyCode?.Trim().ToUpperInvariant(), from, to, cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<ExchangeRateDto>> CreateAsync(CreateExchangeRateRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var baseCurrency = await currencies.GetBaseAsync(cancellationToken);
        if (baseCurrency is null)
        {
            return LedgerErrors.BaseCurrencyMissing;
        }

        var code = request.CurrencyCode.Trim().ToUpperInvariant();
        var currency = await currencies.GetAsync(code, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(code);
        }

        var created = ExchangeRate.Create(currency, baseCurrency, request.RateDate, request.Rate);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await rates.ExistsAsync(code, request.RateDate, cancellationToken))
        {
            return LedgerErrors.RateExists(code, request.RateDate);
        }

        var rate = created.Value;
        rate.ApplyApprovalPolicy(approvals, ExchangeRate.RecordType, currentUser, clock.UtcNow);
        rates.Add(rate);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? rate.ToDto() : LedgerErrors.RateExists(code, request.RateDate);
    }

    public Task<Result<ExchangeRateDto>> CorrectAsync(Guid id, CorrectExchangeRateRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(id, r =>
        {
            var corrected = r.Correct(request.Rate);
            if (corrected.IsSuccess)
            {
                r.ApplyApprovalPolicy(approvals, ExchangeRate.RecordType, currentUser, clock.UtcNow);
            }

            return corrected;
        }, cancellationToken);

    public Task<Result<ExchangeRateDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(id, r => r.Approve(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<ExchangeRateDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(id, r => r.Reject(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public Task<Result<ExchangeRateDto>> ReturnAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        ChangeAsync(id, r => r.Return(currentUser, request?.Remarks, clock.UtcNow), cancellationToken);

    public async Task<Result<ConversionDto>> ConvertAsync(ConvertRequest request, CancellationToken cancellationToken)
    {
        var result = await ConvertToBaseAsync(request.CurrencyCode, request.Amount, request.Date, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error;
        }

        var c = result.Value;
        return new ConversionDto(c.CurrencyCode, c.Amount, c.BaseCurrencyCode, c.Rate, c.RateDate, c.BaseAmount);
    }

    public async Task<string?> GetCodeAsync(CancellationToken cancellationToken) => (await currencies.GetBaseAsync(cancellationToken))?.Code;

    public async Task<Result<CurrencyConversion>> ConvertToBaseAsync(string currencyCode, decimal amount, DateOnly date, CancellationToken cancellationToken)
    {
        var baseCurrency = await currencies.GetBaseAsync(cancellationToken);
        if (baseCurrency is null)
        {
            return LedgerErrors.BaseCurrencyMissing;
        }

        var code = (currencyCode ?? string.Empty).Trim().ToUpperInvariant();
        var currency = await currencies.GetAsync(code, false, cancellationToken);
        if (currency is null)
        {
            return LedgerErrors.CurrencyNotFound(code);
        }

        if (!currency.IsActive)
        {
            return LedgerErrors.CurrencyInactive(code);
        }

        if (amount < 0 || currency.Round(amount) != amount)
        {
            return LedgerErrors.CurrencyAmountInvalid(code, currency.DecimalPlaces);
        }

        if (currency.IsBase)
        {
            return new CurrencyConversion(code, amount, code, 1m, null, amount);
        }

        var rate = await rates.GetEffectiveAsync(code, date, cancellationToken);
        if (rate is null)
        {
            return LedgerErrors.NoRateOnOrBefore(code, date);
        }

        var converted = rate.ToBase(amount, baseCurrency);
        return converted.IsFailure
            ? converted.Error
            : new CurrencyConversion(code, amount, baseCurrency.Code, rate.Rate, rate.RateDate, converted.Value);
    }

    private async Task<Result<ExchangeRateDto>> ChangeAsync(Guid id, Func<ExchangeRate, Result> change, CancellationToken cancellationToken)
    {
        var rate = await rates.GetAsync(id, cancellationToken);
        if (rate is null)
        {
            return LedgerErrors.RateNotFound(id);
        }

        var changed = change(rate);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return rate.ToDto();
    }
}
