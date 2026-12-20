namespace Zen36.Modules.Legal;

public sealed class LegalOptions
{
    public const string SectionName = "Legal";

    /// <summary>Expense account for legal fees when a fee does not name one.</summary>
    public string FeesExpenseAccountCode { get; set; } = string.Empty;

    /// <summary>How far ahead the reminders look by default.</summary>
    public int ReminderDays { get; set; } = 30;
}
