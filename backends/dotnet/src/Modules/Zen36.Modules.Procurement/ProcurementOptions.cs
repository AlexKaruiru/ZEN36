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
}
