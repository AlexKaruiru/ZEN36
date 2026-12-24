using Zen36.Modules.Reporting.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Reporting.Application;

// Shapes match contracts/openapi.yaml exactly. Change the contract first.

public sealed record RunReportRequest(Dictionary<string, string?>? Parameters);

public sealed record ExportReportRequest(string Format, Dictionary<string, string?>? Parameters);

public sealed record ReportResultDto(
    ReportDefinition Report,
    IReadOnlyDictionary<string, object?> Parameters,
    IReadOnlyList<IReadOnlyList<object?>> Rows,
    IReadOnlyList<object?>? Totals,
    IReadOnlyList<string> Notes,
    int TotalRows,
    bool Truncated);

public sealed record ReportRunDto(
    Guid Id, string ReportCode, string Format, Dictionary<string, string?> Parameters, Guid? ScheduleId, string RequestedBy, ReportRunStatus Status,
    int RowCount, string? Error, string? FileName, string? ContentType, int SizeBytes, string? Sha256, DateTimeOffset StartedAt, DateTimeOffset FinishedAt);

public sealed record CreateScheduleRequest(
    string Name, string ReportCode, string Format, Dictionary<string, string?>? Parameters, ScheduleFrequency Frequency, TimeOnly TimeOfDayUtc,
    DayOfWeek? DayOfWeek, int? DayOfMonth);

/// <summary>The report, format and owner stay: earlier runs refer to them.</summary>
public sealed record UpdateScheduleRequest(
    string Name, Dictionary<string, string?>? Parameters, ScheduleFrequency Frequency, TimeOnly TimeOfDayUtc, DayOfWeek? DayOfWeek, int? DayOfMonth);

public sealed record SetScheduleActiveRequest(bool IsActive);

public sealed record ScheduleDto(
    Guid Id, string Name, string ReportCode, string Format, Dictionary<string, string?> Parameters, ScheduleFrequency Frequency, TimeOnly TimeOfDayUtc,
    DayOfWeek? DayOfWeek, int? DayOfMonth, string Owner, bool IsActive, DateTimeOffset NextRunAt, DateTimeOffset? LastRunAt, Guid? LastRunId);

public sealed record ReportFileResult(string FileName, string ContentType, byte[] Content);

public interface IReportingRepository
{
    void Add(ReportRun run);

    void Add(ReportFile file);

    void Add(ReportSchedule schedule);

    Task<ReportRun?> GetRunAsync(Guid id, CancellationToken cancellationToken);

    Task<ReportFile?> GetFileAsync(Guid runId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReportRun>> ListRunsAsync(string? requestedBy, string? reportCode, int take, CancellationToken cancellationToken);

    Task<ReportSchedule?> GetScheduleAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReportSchedule>> ListSchedulesAsync(string? owner, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReportSchedule>> DueSchedulesAsync(DateTimeOffset now, int take, CancellationToken cancellationToken);

    /// <summary>Moves next_run_at from expected to next only if nobody else did: one host runs each slot.</summary>
    Task<bool> TryClaimAsync(Guid scheduleId, DateTimeOffset expectedNextRunAt, DateTimeOffset nextRunAt, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IReportService
{
    IReadOnlyList<ReportDefinition> Catalogue();

    Result<ReportDefinition> Get(string code);

    Task<Result<ReportResultDto>> PreviewAsync(string code, RunReportRequest request, CancellationToken cancellationToken);

    Task<Result<ReportRunDto>> ExportAsync(string code, ExportReportRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReportRunDto>> ListRunsAsync(string? reportCode, int? take, CancellationToken cancellationToken);

    Task<Result<ReportRunDto>> GetRunAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ReportFileResult>> GetFileAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ScheduleDto>> ListSchedulesAsync(CancellationToken cancellationToken);

    Task<Result<ScheduleDto>> CreateScheduleAsync(CreateScheduleRequest request, CancellationToken cancellationToken);

    Task<Result<ScheduleDto>> UpdateScheduleAsync(Guid id, UpdateScheduleRequest request, CancellationToken cancellationToken);

    Task<Result<ScheduleDto>> SetScheduleActiveAsync(Guid id, bool active, CancellationToken cancellationToken);

    /// <summary>Runs every due schedule once (called by the scheduler under a system actor). Returns how many ran.</summary>
    Task<int> RunDueSchedulesAsync(CancellationToken cancellationToken);
}
