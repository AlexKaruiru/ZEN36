using System.Text.RegularExpressions;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>
/// An ISO 4217 currency (KES, USD...). Exactly one is the base currency: the books are kept in it and every
/// exchange rate is "base units per 1 unit of this currency". The base is chosen once and never changes.
/// </summary>
public sealed partial class Currency : AuditableEntity
{
    public const int MaxDecimalPlaces = 4;

    private Currency() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>Minor units: 2 for KES/USD, 0 for JPY/UGX, 3 for KWD.</summary>
    public int DecimalPlaces { get; private set; }

    public bool IsBase { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<Currency> Create(string code, string name, int decimalPlaces, bool isBase)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (!CodePattern().IsMatch(normalized))
        {
            return LedgerErrors.CurrencyCodeInvalid;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return LedgerErrors.CurrencyNameRequired;
        }

        if (decimalPlaces is < 0 or > MaxDecimalPlaces)
        {
            return LedgerErrors.CurrencyDecimalsInvalid;
        }

        return new Currency { Code = normalized, Name = name.Trim(), DecimalPlaces = decimalPlaces, IsBase = isBase, IsActive = true };
    }

    public Result Deactivate()
    {
        if (IsBase)
        {
            return LedgerErrors.BaseCurrencyCannotDeactivate(Code);
        }

        if (!IsActive)
        {
            return LedgerErrors.CurrencyAlreadyInState(Code, active: false);
        }

        IsActive = false;
        return Result.Success();
    }

    public Result Activate()
    {
        if (IsActive)
        {
            return LedgerErrors.CurrencyAlreadyInState(Code, active: true);
        }

        IsActive = true;
        return Result.Success();
    }

    /// <summary>Rounds to this currency's minor units, half away from zero.</summary>
    public decimal Round(decimal amount) => decimal.Round(amount, DecimalPlaces, MidpointRounding.AwayFromZero);

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex CodePattern();
}

/// <summary>
/// Base units per 1 unit of <see cref="CurrencyCode"/> on <see cref="RateDate"/> (e.g. USD 129.5 when KES is base).
/// One rate per currency per day; a lookup uses the latest Approved rate on or before the date.
/// Maker-checker per the installation's approval policy ("fin.exchange_rate"). Posted documents keep the rate
/// they used, so correcting a rate later never changes history.
/// </summary>
public sealed class ExchangeRate : ApprovableEntity
{
    public const string RecordType = "fin.exchange_rate";

    public const int RateDecimals = 8;

    private ExchangeRate() { } // EF Core

    public string CurrencyCode { get; private set; } = string.Empty;

    public DateOnly RateDate { get; private set; }

    public decimal Rate { get; private set; }

    public static Result<ExchangeRate> Create(Currency currency, Currency baseCurrency, DateOnly rateDate, decimal rate)
    {
        if (currency.IsBase || currency.Code == baseCurrency.Code)
        {
            return LedgerErrors.RateForBaseCurrency(currency.Code);
        }

        if (!currency.IsActive)
        {
            return LedgerErrors.CurrencyInactive(currency.Code);
        }

        var checkedRate = CheckRate(rate);
        return checkedRate.IsFailure
            ? checkedRate.Error
            : new ExchangeRate { CurrencyCode = currency.Code, RateDate = rateDate, Rate = rate };
    }

    /// <summary>Corrects the rate; it needs approval again (when the policy requires it).</summary>
    public Result Correct(decimal rate)
    {
        var checkedRate = CheckRate(rate);
        if (checkedRate.IsFailure)
        {
            return checkedRate;
        }

        Rate = rate;
        MarkEdited();
        return Result.Success();
    }

    /// <summary>Foreign amount to base, rounded to the base currency's minor units.</summary>
    public Result<decimal> ToBase(decimal amount, Currency baseCurrency)
    {
        if (Status != ApprovalStatus.Approved)
        {
            return LedgerErrors.RateNotApproved(CurrencyCode, RateDate);
        }

        return baseCurrency.Round(amount * Rate);
    }

    private static Result CheckRate(decimal rate) =>
        rate <= 0 || decimal.Round(rate, RateDecimals) != rate ? LedgerErrors.RateInvalid : Result.Success();
}
