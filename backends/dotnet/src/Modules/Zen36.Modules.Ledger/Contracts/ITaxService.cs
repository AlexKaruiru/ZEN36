using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Contracts;

/// <summary>How other modules (Sales, Procurement, POS...) work out tax. They never read tax codes directly.</summary>
public interface ITaxService
{
    /// <summary>Splits an amount with an active tax code. Inclusive: the amount is gross; otherwise it is net.</summary>
    Task<Result<TaxCalculation>> CalculateAsync(string taxCode, decimal amount, bool inclusive, CancellationToken cancellationToken);
}

/// <summary>The tax codes to choose from in another module's forms (POS), for users who may not see the ledger itself.</summary>
public interface ITaxCodeList
{
    /// <summary>Approved and active codes only: those a document may use today.</summary>
    Task<IReadOnlyList<TaxCodeInfo>> ListUsableAsync(CancellationToken cancellationToken);
}

/// <param name="Rate">Percent, e.g. 16.</param>
/// <param name="ForSales">It has an account for tax on sales.</param>
/// <param name="ForPurchases">It has an account for tax on purchases.</param>
public sealed record TaxCodeInfo(string Code, string Name, decimal Rate, bool ForSales = true, bool ForPurchases = true);

/// <summary>Net + Tax = Gross exactly. Post tax to OutputAccountCode on sales, InputAccountCode on purchases.</summary>
public sealed record TaxCalculation(
    string TaxCode,
    decimal Rate,
    decimal Net,
    decimal Tax,
    decimal Gross,
    string? OutputAccountCode,
    string? InputAccountCode);
