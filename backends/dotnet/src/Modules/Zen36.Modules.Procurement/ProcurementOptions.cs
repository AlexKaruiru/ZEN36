namespace Zen36.Modules.Procurement;

public sealed class ProcurementOptions
{
    public const string SectionName = "Procurement";

    /// <summary>Decimals order amounts are rounded to.</summary>
    public int AmountDecimals { get; set; } = 2;

    /// <summary>
    /// Liability account credited when stock is received and debited when the supplier invoice is matched
    /// ("goods received not invoiced"). Required once orders have stock items.
    /// </summary>
    public string GoodsReceivedNotInvoicedAccountCode { get; set; } = string.Empty;

    /// <summary>
    /// Liability account credited when landed cost is added to stock and debited by the bills of the carrier or agent. Empty: the same as
    /// <see cref="GoodsReceivedNotInvoicedAccountCode"/>.
    /// </summary>
    public string LandedCostAccountCode { get; set; } = string.Empty;

    /// <summary>Expense account for the landed cost of goods that are gone, e.g. cost of sales. Empty: each item's adjustment account.</summary>
    public string SoldGoodsCostAccountCode { get; set; } = string.Empty;
}
