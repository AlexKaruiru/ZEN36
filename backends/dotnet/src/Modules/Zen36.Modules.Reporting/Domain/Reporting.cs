using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Reporting.Domain;

public static class ReportingErrors
{
    public static Error ReportNotFound(string code) => Error.NotFound("rpt.report_not_found", $"Report '{code}' not found.");

    public static Error NotAllowed(string code) => Error.Forbidden("rpt.report_not_allowed", $"You may not run report '{code}'.");

    public static Error Parameter(string name, string message) =>
        Error.Validation("rpt.parameter_invalid", message, new Dictionary<string, string[]> { [name] = [message] });

    public static Error FormatUnknown(string format) => Error.Validation("rpt.format_unknown", $"Output format '{format}' is not available.");

    public static Error TooManyRows(int max) => Error.Rule("rpt.too_many_rows", $"The report returned more than {max} rows; narrow the parameters.");

    public static Error FileTooLarge(int max) => Error.Rule("rpt.file_too_large", $"The output is larger than {max} bytes; narrow the parameters.");

    public static Error BadShape(string code) => Error.Failure("rpt.bad_dataset", $"Report '{code}' returned rows that do not match its columns.");

    public static readonly Error RunNotFound = Error.NotFound("rpt.run_not_found", "Report run not found.");

    public static readonly Error NoFile = Error.NotFound("rpt.run_no_file", "This run has no file (it failed).");

    public static readonly Error ScheduleNotFound = Error.NotFound("rpt.schedule_not_found", "Schedule not found.");

    public static Error ScheduleInvalid(string message) => Error.Validation("rpt.schedule_invalid", message);
}

public enum ReportRunStatus
{
    Succeeded,
    Failed,
}

public enum ScheduleFrequency
{
    Daily,
    Weekly,
    Monthly,
}

/// <summary>One export (on demand or scheduled). Written once, never changed. The file sits in ReportFile.</summary>
public sealed class ReportRun : AuditableEntity
{
    private ReportRun()
    {
    }

    public string ReportCode { get; private set; } = string.Empty;

    public string Format { get; private set; } = string.Empty;

    public string ParametersJson { get; private set; } = "{}";

    public Guid? ScheduleId { get; private set; }

    /// <summary>The user the report ran for (the schedule owner for scheduled runs).</summary>
    public string RequestedBy { get; private set; } = string.Empty;

    public ReportRunStatus Status { get; private set; }

    public int RowCount { get; private set; }

    public string? Error { get; private set; }

    public string? FileName { get; private set; }

    public string? ContentType { get; private set; }

    public int SizeBytes { get; private set; }

    public string? Sha256 { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset FinishedAt { get; private set; }

    public static ReportRun Succeeded(string reportCode, string format, string parametersJson, Guid? scheduleId, string requestedBy, int rowCount,
        string fileName, string contentType, byte[] content, DateTimeOffset startedAt, DateTimeOffset finishedAt) =>
        new()
        {
            ReportCode = reportCode, Format = format, ParametersJson = parametersJson, ScheduleId = scheduleId, RequestedBy = requestedBy,
            Status = ReportRunStatus.Succeeded, RowCount = rowCount, FileName = fileName, ContentType = contentType, SizeBytes = content.Length,
            Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(content)), StartedAt = startedAt, FinishedAt = finishedAt,
        };

    public static ReportRun Failed(string reportCode, string format, string parametersJson, Guid? scheduleId, string requestedBy, string error,
        DateTimeOffset startedAt, DateTimeOffset finishedAt) =>
        new()
        {
            ReportCode = reportCode, Format = format, ParametersJson = parametersJson, ScheduleId = scheduleId, RequestedBy = requestedBy,
            Status = ReportRunStatus.Failed, Error = error.Length > 1000 ? error[..1000] : error, StartedAt = startedAt, FinishedAt = finishedAt,
        };
}

/// <summary>Output bytes of a run, kept apart so lists never load them. Id = run id.</summary>
public sealed class ReportFile : Entity
{
    private ReportFile()
    {
    }

    public ReportFile(Guid runId, byte[] content)
    {
        Id = runId;
        Content = content;
    }

    public byte[] Content { get; private set; } = [];
}

/// <summary>Run a report on a timetable (UTC) for its owner, with the owner's permissions at run time.</summary>
public sealed class ReportSchedule : AuditableEntity
{
    private ReportSchedule()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string ReportCode { get; private set; } = string.Empty;

    public string Format { get; private set; } = string.Empty;

    /// <summary>Raw values, resolved at each run, so "@prevMonthStart" moves with the calendar.</summary>
    public string ParametersJson { get; private set; } = "{}";

    public ScheduleFrequency Frequency { get; private set; }

    public TimeOnly TimeOfDayUtc { get; private set; }

    public DayOfWeek? DayOfWeek { get; private set; }

    public int? DayOfMonth { get; private set; }

    public string Owner { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public DateTimeOffset NextRunAt { get; private set; }

    public DateTimeOffset? LastRunAt { get; private set; }

    public Guid? LastRunId { get; private set; }

    public static Result<ReportSchedule> Create(string name, string reportCode, string format, string parametersJson, ScheduleFrequency frequency,
        TimeOnly timeOfDayUtc, DayOfWeek? dayOfWeek, int? dayOfMonth, string owner, DateTimeOffset now)
    {
        var schedule = new ReportSchedule { ReportCode = reportCode, Format = format, Owner = owner, IsActive = true };
        var set = schedule.Change(name, parametersJson, frequency, timeOfDayUtc, dayOfWeek, dayOfMonth, now);
        return set.IsFailure ? set.Error : schedule;
    }

    public Result Change(string name, string parametersJson, ScheduleFrequency frequency, TimeOnly timeOfDayUtc, DayOfWeek? dayOfWeek, int? dayOfMonth, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
        {
            return ReportingErrors.ScheduleInvalid("Name is required (at most 100 characters).");
        }

        if (frequency == ScheduleFrequency.Weekly && dayOfWeek is null)
        {
            return ReportingErrors.ScheduleInvalid("A weekly schedule needs dayOfWeek.");
        }

        if (frequency == ScheduleFrequency.Monthly && dayOfMonth is not (>= 1 and <= 28))
        {
            return ReportingErrors.ScheduleInvalid("A monthly schedule needs dayOfMonth 1 to 28.");
        }

        (Name, ParametersJson, Frequency, TimeOfDayUtc) = (name.Trim(), parametersJson, frequency, timeOfDayUtc);
        DayOfWeek = frequency == ScheduleFrequency.Weekly ? dayOfWeek : null;
        DayOfMonth = frequency == ScheduleFrequency.Monthly ? dayOfMonth : null;
        NextRunAt = NextAfter(now);
        return Result.Success();
    }

    /// <summary>First slot strictly after <paramref name="after"/>. Missed slots (server down) are skipped, not caught up.</summary>
    public DateTimeOffset NextAfter(DateTimeOffset after)
    {
        var day = DateOnly.FromDateTime(after.UtcDateTime);
        for (var i = 0; i < 62; i++, day = day.AddDays(1))
        {
            var fits = Frequency switch
            {
                ScheduleFrequency.Daily => true,
                ScheduleFrequency.Weekly => day.DayOfWeek == DayOfWeek,
                _ => day.Day == DayOfMonth,
            };
            var at = new DateTimeOffset(day.ToDateTime(TimeOfDayUtc), TimeSpan.Zero);
            if (fits && at > after)
            {
                return at;
            }
        }

        throw new InvalidOperationException("No schedule slot in 62 days.");
    }

    public void SetActive(bool active, DateTimeOffset now)
    {
        if (active && !IsActive)
        {
            NextRunAt = NextAfter(now);
        }

        IsActive = active;
    }

    public void MarkRan(Guid runId, DateTimeOffset at, DateTimeOffset nextRunAt)
    {
        LastRunId = runId;
        LastRunAt = at;
        NextRunAt = nextRunAt;
    }
}
