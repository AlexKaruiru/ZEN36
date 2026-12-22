namespace Zen36.Modules.Tax;

/// <summary>Section "Tax" of appsettings.</summary>
public sealed class TaxOptions
{
    public const string SectionName = "Tax";

    /// <summary>The business's own tax number (KRA PIN), sent with eTIMS invoices.</summary>
    public string Pin { get; set; } = string.Empty;

    /// <summary>Ledger tax codes at 0% that are exempt (the other 0% codes count as zero-rated on the VAT return).</summary>
    public List<string> ExemptTaxCodes { get; set; } = ["E"];

    public EtimsOptions Etims { get; set; } = new();
}

public sealed class EtimsOptions
{
    /// <summary>Off (default), or Simulate (made-up control numbers, for testing). Live OSCU/VSCU is not built yet.</summary>
    public string Mode { get; set; } = "Off";

    public int MaxAttempts { get; set; } = 5;
}
