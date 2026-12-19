namespace Zen36.Modules.Hr;

public sealed class HrOptions
{
    public const string SectionName = "Hr";

    /// <summary>Decimals pay amounts are rounded to (per item).</summary>
    public int AmountDecimals { get; set; } = 2;

    /// <summary>Expense account debited with basic salaries.</summary>
    public string SalariesExpenseAccountCode { get; set; } = string.Empty;

    /// <summary>Liability account credited with net pay until it is paid out (through cash and bank).</summary>
    public string NetPayAccountCode { get; set; } = string.Empty;
}
