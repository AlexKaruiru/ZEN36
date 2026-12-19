namespace Zen36.Modules.Inventory;

public sealed class InventoryOptions
{
    public const string SectionName = "Inventory";

    /// <summary>Decimals stock values are rounded to (the base currency's). Stock is valued in base currency.</summary>
    public int AmountDecimals { get; set; } = 2;
}
