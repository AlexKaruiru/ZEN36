namespace Zen36.Modules.Reporting;

public sealed class ReportingOptions
{
    public const string SectionName = "Reporting";

    /// <summary>A report returning more rows than this is refused (narrow the parameters, or use a BI tool).</summary>
    public int MaxRows { get; set; } = 50_000;

    /// <summary>Rows returned by the on-screen preview; exports always carry every row.</summary>
    public int PreviewRows { get; set; } = 500;

    /// <summary>Largest stored export file.</summary>
    public int MaxFileBytes { get; set; } = 20 * 1024 * 1024;

    public bool SchedulerEnabled { get; set; } = true;

    public int SchedulerPollSeconds { get; set; } = 60;
}
