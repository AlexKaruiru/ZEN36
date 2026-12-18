using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>How other modules (Sales, Procurement, POS...) work out tax. They never read tax codes directly.</summary>
public interface ITaxService
{
    /// <summary>Splits an amount with an active tax code. Inclusive: the amount is gross; otherwise it is net.</summary>
    Task<Result<TaxCalculation>> CalculateAsync(string taxCode, decimal amount, bool inclusive, CancellationToken cancellationToken);
}

/// <summary>Net + Tax = Gross exactly. Post tax to OutputAccountCode on sales, InputAccountCode on purchases.</summary>
public sealed record TaxCalculation(
    string TaxCode,
    decimal Rate,
    decimal Net,
    decimal Tax,
    decimal Gross,
    string? OutputAccountCode,
    string? InputAccountCode);
