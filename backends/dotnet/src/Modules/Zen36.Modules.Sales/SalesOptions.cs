namespace Zen36.Modules.Sales;

public sealed class SalesOptions
{
    public const string SectionName = "Sales";

    /// <summary>Decimals order amounts are rounded to.</summary>
    public int AmountDecimals { get; set; } = 2;

    /// <summary>Expense account debited with the inventory cost of stock delivered. Required once orders have stock items.</summary>
    public string CostOfSalesAccountCode { get; set; } = string.Empty;
}
