using Zen36.SharedKernel;

namespace Zen36.Modules.Desk;

public sealed class DeskOptions
{
    public const string SectionName = "Desk";

    private TimeSpan? _offset;

    /// <summary>
    /// Settings file only: how far the clock of the working hours is ahead of UTC. Not set: that of
    /// the company's time zone. Not yet: clients in more than one time zone.
    /// </summary>
    public TimeSpan UtcOffset { get => _offset ?? BusinessTime.Local(DateTimeOffset.UtcNow).Offset; set => _offset = value; }

    /// <summary>Settings file only: folder for the files on tickets (outside the web root; back it up with the database). Uploads are refused while empty.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public int MaxFileMegabytes { get; set; } = 50;

    /// <summary>A solved ticket nobody reopened closes by itself after so many days; 0 = never.</summary>
    public int AutoCloseDays { get; set; } = 7;

    /// <summary>Settings file only. Never accepted (executables and scripts).</summary>
    public string[] BlockedExtensions { get; set; } = [".exe", ".dll", ".bat", ".cmd", ".com", ".msi", ".ps1", ".sh", ".js", ".vbs", ".scr", ".jar"];
}
