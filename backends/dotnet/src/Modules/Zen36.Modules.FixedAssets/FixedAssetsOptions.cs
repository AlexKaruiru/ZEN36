namespace Zen36.Modules.FixedAssets;

public sealed class FixedAssetsOptions
{
    public const string SectionName = "FixedAssets";

    /// <summary>Decimals amounts are rounded to (the base currency's). Assets are in base currency.</summary>
    public int AmountDecimals { get; set; } = 2;
}
