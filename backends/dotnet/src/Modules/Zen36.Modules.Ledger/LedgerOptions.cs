namespace Zen36.Modules.Ledger;

/// <summary>appsettings section "Ledger". Per client.</summary>
public sealed class LedgerOptions
{
    public const string SectionName = "Ledger";

    /// <summary>Account for realised exchange gains (credit) and losses (debit) when receipts settle foreign invoices.</summary>
    public string? RealizedFxAccountCode { get; set; }
}
