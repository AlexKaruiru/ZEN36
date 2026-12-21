namespace Zen36.Modules.Pos;

public sealed class PosOptions
{
    public const string SectionName = "Pos";

    /// <summary>Income account for till sales (net of tax).</summary>
    public string RevenueAccountCode { get; set; } = string.Empty;

    /// <summary>Expense account debited when shift stock is issued at cost.</summary>
    public string CostOfSalesAccountCode { get; set; } = string.Empty;

    /// <summary>Cash over/short at cash-up (counted vs expected).</summary>
    public string CashOverShortAccountCode { get; set; } = string.Empty;
}
