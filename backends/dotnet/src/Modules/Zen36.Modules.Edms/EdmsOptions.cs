namespace Zen36.Modules.Edms;

public sealed class EdmsOptions
{
    public const string SectionName = "Edms";

    /// <summary>Folder for stored files (outside the web root; back it up with the database). Uploads are refused while empty.</summary>
    public string StoragePath { get; set; } = string.Empty;

    public int MaxFileMegabytes { get; set; } = 25;

    /// <summary>When not empty, only these extensions (".pdf") are accepted.</summary>
    public string[] AllowedExtensions { get; set; } = [];

    /// <summary>Never accepted (executables and scripts).</summary>
    public string[] BlockedExtensions { get; set; } = [".exe", ".dll", ".bat", ".cmd", ".com", ".msi", ".ps1", ".sh", ".js", ".vbs", ".scr", ".jar"];
}
