namespace Zen36.Modules.Identity;

/// <summary>The mail server (settings file only: the password is a secret). Give Host, or PickupFolder for tests.</summary>
public sealed class MailOptions
{
    public const string SectionName = "Mail";

    public string Host { get; set; } = string.Empty;

    /// <summary>587 with STARTTLS. Port 465 (TLS from the first byte) does not work with the client of .NET.</summary>
    public int Port { get; set; } = 587;

    public bool UseTls { get; set; } = true;

    public string User { get; set; } = string.Empty;

    /// <summary>In appsettings.*.local.json or the environment (Mail__Password), never in git.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>The address the mail comes from; the name beside it is the company's.</summary>
    public string From { get; set; } = string.Empty;

    /// <summary>When set, nothing leaves the machine: each message is written here as an .eml file.</summary>
    public string PickupFolder { get; set; } = string.Empty;

    public int MaxAttempts { get; set; } = 5;

    public bool ToFolder => !string.IsNullOrWhiteSpace(PickupFolder);

    public bool IsReady => !string.IsNullOrWhiteSpace(From) && (ToFolder || !string.IsNullOrWhiteSpace(Host));
}
