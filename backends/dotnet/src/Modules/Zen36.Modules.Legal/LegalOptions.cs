namespace Zen36.Modules.Legal;

public sealed class LegalOptions
{
    public const string SectionName = "Legal";

    /// <summary>Expense account for legal fees when a fee does not name one.</summary>
    public string FeesExpenseAccountCode { get; set; } = string.Empty;

    /// <summary>What a new contract's value starts with; the form may change it.</summary>
    public string CurrencyCode { get; set; } = "KES";

    /// <summary>How far ahead the reminders look by default.</summary>
    public int ReminderDays { get; set; } = 30;
}
