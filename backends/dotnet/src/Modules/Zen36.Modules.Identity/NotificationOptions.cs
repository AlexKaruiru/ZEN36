namespace Zen36.Modules.Identity;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>At most one e-mail per person in this time: everything new goes into the next one.</summary>
    public int MailEveryMinutes { get; set; } = 15;

    public int KeepDays { get; set; } = 180;

    /// <summary>Settings file only: where people open the application, e.g. "https://erp.client.co.ke". Empty: mails have no links.</summary>
    public string AppUrl { get; set; } = string.Empty;
}
