namespace Zen36.Modules.Sales;

public sealed class SalesOptions
{
    public const string SectionName = "Sales";

    /// <summary>Decimals order amounts are rounded to.</summary>
    public int AmountDecimals { get; set; } = 2;

    /// <summary>Expense account debited with the inventory cost of stock delivered. Required once orders have stock items.</summary>
    public string CostOfSalesAccountCode { get; set; } = string.Empty;

    /// <summary>Stop an order that puts the customer over the credit limit, or whose customer pays too late; someone with the right may still allow it.</summary>
    public bool CheckCredit { get; set; } = true;

    /// <summary>How many days an invoice may be late before the customer's next order is stopped.</summary>
    public int OverdueDaysAllowed { get; set; } = 30;

    /// <summary>An approved order keeps its stock: orders approved later cannot be delivered from it.</summary>
    public bool ReserveStock { get; set; } = true;
}
