using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>How other modules turn a foreign amount into the base currency. They never read rates directly.</summary>
public interface IExchangeRateService
{
    /// <summary>
    /// Uses the latest approved rate on or before <paramref name="date"/>. The base currency converts at 1.
    /// Store the returned Rate and RateDate on the document: history must not move when a rate is corrected.
    /// </summary>
    Task<Result<CurrencyConversion>> ConvertToBaseAsync(string currencyCode, decimal amount, DateOnly date, CancellationToken cancellationToken);
}

/// <summary>The currency the books are kept in, to propose in another module's forms.</summary>
public interface IBaseCurrency
{
    /// <summary>Null: no currency is set up yet.</summary>
    Task<string?> GetCodeAsync(CancellationToken cancellationToken);
}

public sealed record CurrencyConversion(
    string CurrencyCode,
    decimal Amount,
    string BaseCurrencyCode,
    decimal Rate,
    DateOnly? RateDate,
    decimal BaseAmount);
