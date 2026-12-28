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

    /// <summary>When set, nothing leaves the machine (but see <see cref="OnlyTo"/>): each message is written here as an .eml file.</summary>
    public string PickupFolder { get; set; } = string.Empty;

    public int MaxAttempts { get; set; } = 5;

    /// <summary>
    /// For trials with a real server: only these addresses (separated by commas) get mail; the rest goes to <see cref="PickupFolder"/>,
    /// so made-up customers are never written to. Empty: everybody.
    /// </summary>
    public string OnlyTo { get; set; } = string.Empty;

    public bool HasFolder => !string.IsNullOrWhiteSpace(PickupFolder);

    /// <summary>Nothing leaves the machine.</summary>
    public bool ToFolder => HasFolder && string.IsNullOrWhiteSpace(OnlyTo);

    /// <summary>Whether this message must not leave the machine: one address outside the list is enough.</summary>
    public bool KeepsBack(IEnumerable<string> recipients) =>
        ToFolder || (!string.IsNullOrWhiteSpace(OnlyTo)
            && recipients.Except(OnlyTo.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase).Any());

    public bool IsReady => !string.IsNullOrWhiteSpace(From) && (ToFolder || !string.IsNullOrWhiteSpace(Host));
}
