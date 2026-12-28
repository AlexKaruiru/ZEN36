namespace Zen36.Modules.Desk;

public sealed class DeskOptions
{
    public const string SectionName = "Desk";

    /// <summary>
    /// Settings file only: how far the clock of the working hours is ahead of UTC. A fixed offset, as the host runs without
    /// ICU data (no zone names on Windows). Not yet: countries with summer time.
    /// </summary>
    public TimeSpan UtcOffset { get; set; } = TimeSpan.FromHours(3);

    /// <summary>Settings file only: folder for the files on tickets (outside the web root; back it up with the database). Uploads are refused while empty.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public int MaxFileMegabytes { get; set; } = 50;

    /// <summary>A solved ticket nobody reopened closes by itself after so many days; 0 = never.</summary>
    public int AutoCloseDays { get; set; } = 7;

    /// <summary>Settings file only. Never accepted (executables and scripts).</summary>
    public string[] BlockedExtensions { get; set; } = [".exe", ".dll", ".bat", ".cmd", ".com", ".msi", ".ps1", ".sh", ".js", ".vbs", ".scr", ".jar"];
}
