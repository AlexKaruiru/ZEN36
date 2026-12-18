namespace Zen36.Modules.Ledger;

/// <summary>appsettings section "Ledger". Per client.</summary>
public sealed class LedgerOptions
{
    public const string SectionName = "Ledger";

    /// <summary>Account for realised exchange gains (credit) and losses (debit) when receipts settle foreign invoices.</summary>
    public string? RealizedFxAccountCode { get; set; }

    /// <summary>Equity account that year-end close moves the year's profit or loss into.</summary>
    public string? RetainedEarningsAccountCode { get; set; }
}
