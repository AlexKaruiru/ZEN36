using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Reporting.Application.Engines;
using Zen36.Modules.Reporting.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Reporting.Application.Services;

/// <summary>
/// Report catalogue = every IReportSource registered by a switched-on module, filtered by the caller's permissions.
/// Preview returns rows as JSON; export renders a file with an engine and stores it as a run (who, when, parameters,
/// SHA-256). Schedules run for their owner, re-checking the owner's permissions at every run.
/// </summary>
public sealed class ReportService(
    IEnumerable<IReportSource> sources,
    IEnumerable<IReportEngine> engines,
    IReportingRepository store,
    IUserPermissionSource ownerPermissions,
    ICurrentUser user,
    IClock clock,
    IOptions<ReportingOptions> options,
    ILogger<ReportService> logger) : IReportService
{
    public const string ViewAllRuns = "rpt.runs.view_all";
    public const string ManageSchedules = "rpt.schedules.manage";

    private readonly ReportingOptions _options = options.Value;
    private readonly Dictionary<string, (ReportDefinition Report, IReportSource Source)> _reports =
        sources.SelectMany(s => s.Reports.Select(r => (r, s))).ToDictionary(x => x.r.Code, x => (x.r, x.s), StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ReportDefinition> Catalogue() =>
        [.. _reports.Values.Select(x => x.Report).Where(r => user.HasPermission(r.Permission)).OrderBy(r => r.Module).ThenBy(r => r.Name)];

    public Result<ReportDefinition> Get(string code)
    {
        var found = Find(code, null);
        if (found.IsFailure)
        {
            return found.Error;
        }

        return found.Value.Report;
    }

    public async Task<Result<ReportResultDto>> PreviewAsync(string code, RunReportRequest request, CancellationToken cancellationToken)
    {
        var found = Find(code, null);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (report, source) = found.Value;
        var data = await ExecuteAsync(report, source, request.Parameters ?? [], cancellationToken);
        if (data.IsFailure)
        {
            return data.Error;
        }

        var (args, dataset) = data.Value;
        var take = Math.Clamp(_options.PreviewRows, 1, _options.MaxRows);
        return new ReportResultDto(report, args.Values, [.. dataset.Rows.Take(take)], dataset.Totals, dataset.Notes ?? [], dataset.Rows.Count, dataset.Rows.Count > take);
    }

    public async Task<Result<ReportRunDto>> ExportAsync(string code, ExportReportRequest request, CancellationToken cancellationToken)
    {
        var found = Find(code, null);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var run = await RenderAndStoreAsync(found.Value.Report, found.Value.Source, request.Format, request.Parameters ?? [], null, user.UserName!, cancellationToken);
        if (run.IsFailure)
        {
            return run.Error;
        }

        await store.SaveChangesAsync(cancellationToken);
        return ToDto(run.Value);
    }

    public async Task<IReadOnlyList<ReportRunDto>> ListRunsAsync(string? reportCode, int? take, CancellationToken cancellationToken) =>
        [.. (await store.ListRunsAsync(user.HasPermission(ViewAllRuns) ? null : user.UserName, reportCode, Math.Clamp(take ?? 100, 1, 1000), cancellationToken)).Select(ToDto)];

    public async Task<Result<ReportRunDto>> GetRunAsync(Guid id, CancellationToken cancellationToken) =>
        await VisibleRunAsync(id, cancellationToken) is { } run ? ToDto(run) : ReportingErrors.RunNotFound;

    public async Task<Result<ReportFileResult>> GetFileAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await VisibleRunAsync(id, cancellationToken) is not { } run)
        {
            return ReportingErrors.RunNotFound;
        }

        return run.Status == ReportRunStatus.Succeeded && await store.GetFileAsync(id, cancellationToken) is { } file
            ? new ReportFileResult(run.FileName!, run.ContentType!, file.Content)
            : ReportingErrors.NoFile;
    }

    public async Task<IReadOnlyList<ScheduleDto>> ListSchedulesAsync(CancellationToken cancellationToken) =>
        [.. (await store.ListSchedulesAsync(user.HasPermission(ViewAllRuns) ? null : user.UserName, cancellationToken)).Select(ToDto)];

    public async Task<Result<ScheduleDto>> UpdateScheduleAsync(Guid id, UpdateScheduleRequest request, CancellationToken cancellationToken)
    {
        var schedule = await store.GetScheduleAsync(id, true, cancellationToken);
        if (schedule is null || schedule.Owner != user.UserName) // it runs with the owner's permissions: nobody else says on what
        {
            return ReportingErrors.ScheduleNotFound;
        }

        var found = Find(schedule.ReportCode, null);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var raw = request.Parameters ?? [];
        var args = ResolveArgs(found.Value.Report, raw);
        if (args.IsFailure)
        {
            return args.Error;
        }

        var changed = schedule.Change(request.Name, Json(raw), request.Frequency, request.TimeOfDayUtc, request.DayOfWeek, request.DayOfMonth, clock.UtcNow);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await store.SaveChangesAsync(cancellationToken);
        return ToDto(schedule);
    }

    public async Task<Result<ScheduleDto>> CreateScheduleAsync(CreateScheduleRequest request, CancellationToken cancellationToken)
    {
        var found = Find(request.ReportCode, null);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var raw = request.Parameters ?? [];
        var args = ResolveArgs(found.Value.Report, raw);
        if (args.IsFailure)
        {
            return args.Error;
        }

        if (Engine(request.Format) is null)
        {
            return ReportingErrors.FormatUnknown(request.Format);
        }

        var schedule = ReportSchedule.Create(request.Name, found.Value.Report.Code, request.Format.ToLowerInvariant(), Json(raw), request.Frequency, request.TimeOfDayUtc,
            request.DayOfWeek, request.DayOfMonth, user.UserName!, clock.UtcNow);
        if (schedule.IsFailure)
        {
            return schedule.Error;
        }

        store.Add(schedule.Value);
        await store.SaveChangesAsync(cancellationToken);
        return ToDto(schedule.Value);
    }

    public async Task<Result<ScheduleDto>> SetScheduleActiveAsync(Guid id, bool active, CancellationToken cancellationToken)
    {
        var schedule = await store.GetScheduleAsync(id, true, cancellationToken);
        if (schedule is null || (schedule.Owner != user.UserName && !user.HasPermission(ViewAllRuns)))
        {
            return ReportingErrors.ScheduleNotFound;
        }

        schedule.SetActive(active, clock.UtcNow);
        await store.SaveChangesAsync(cancellationToken);
        return ToDto(schedule);
    }

    public async Task<int> RunDueSchedulesAsync(CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var ran = 0;
        foreach (var due in await store.DueSchedulesAsync(now, 50, cancellationToken))
        {
            var next = due.NextAfter(now);
            if (!await store.TryClaimAsync(due.Id, due.NextRunAt, next, cancellationToken))
            {
                continue;
            }

            var raw = JsonSerializer.Deserialize<Dictionary<string, string?>>(due.ParametersJson) ?? [];
            var granted = await ownerPermissions.GetPermissionsAsync(due.Owner, cancellationToken) ?? []; // null: the owner may not sign in any more
            var found = Find(due.ReportCode, granted);
            Result<ReportRun> run;
            try
            {
                using var actor = SystemActor.Begin(user.UserName!, await ownerPermissions.GetOrgUnitsAsync(due.Owner, cancellationToken));
                run = found.IsFailure
                    ? found.Error
                    : await RenderAndStoreAsync(found.Value.Report, found.Value.Source, due.Format, raw, due.Id, due.Owner, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Scheduled report {ScheduleId} ({ReportCode}) failed", due.Id, due.ReportCode);
                run = Error.Failure("rpt.run_failed", "The report failed; see the server log.");
            }

            var record = run.IsSuccess ? run.Value : ReportRun.Failed(due.ReportCode, due.Format, due.ParametersJson, due.Id, due.Owner, run.Error.Message, now, clock.UtcNow);
            if (run.IsFailure)
            {
                store.Add(record);
            }

            var schedule = await store.GetScheduleAsync(due.Id, true, cancellationToken);
            schedule?.MarkRan(record.Id, now, next);
            await store.SaveChangesAsync(cancellationToken);
            ran++;
        }

        return ran;
    }

    /// <summary>Report by code that the caller (or a schedule owner's <paramref name="granted"/> permissions) may run.</summary>
    private Result<(ReportDefinition Report, IReportSource Source)> Find(string code, IReadOnlyCollection<string>? granted)
    {
        if (!_reports.TryGetValue(code ?? string.Empty, out var found))
        {
            return ReportingErrors.ReportNotFound(code ?? string.Empty);
        }

        var allowed = granted is null ? user.HasPermission(found.Report.Permission) : granted.Contains(found.Report.Permission);
        return allowed ? found : ReportingErrors.NotAllowed(found.Report.Code);
    }

    private async Task<Result<ReportRun>> RenderAndStoreAsync(ReportDefinition report, IReportSource source, string format, IReadOnlyDictionary<string, string?> raw,
        Guid? scheduleId, string requestedBy, CancellationToken cancellationToken)
    {
        if (Engine(format) is not { } engine)
        {
            return ReportingErrors.FormatUnknown(format);
        }

        var started = clock.UtcNow;
        var data = await ExecuteAsync(report, source, raw, cancellationToken);
        if (data.IsFailure)
        {
            return data.Error;
        }

        var used = data.Value.Args.Values.Where(v => v.Value is not null).ToDictionary(v => v.Key, v => (string?)Cell.Text(v.Value)); // days, not "@today"
        var labels = report.Parameters.Where(p => used.ContainsKey(p.Name)).ToDictionary(p => p.Label, p => used[p.Name]);
        var content = engine.Render(report, data.Value.Data, labels, started, requestedBy);
        if (content.Length > _options.MaxFileBytes)
        {
            return ReportingErrors.FileTooLarge(_options.MaxFileBytes);
        }

        var fileName = $"{report.Code.Replace('.', '-')}-{started:yyyyMMdd-HHmmss}.{engine.Extension}";
        var run = ReportRun.Succeeded(report.Code, engine.Format, Json(used), scheduleId, requestedBy, data.Value.Data.Rows.Count, fileName, engine.ContentType, content,
            started, clock.UtcNow);
        store.Add(run);
        store.Add(new ReportFile(run.Id, content));
        return run;
    }

    private async Task<Result<(ReportArgs Args, ReportDataset Data)>> ExecuteAsync(ReportDefinition report, IReportSource source, IReadOnlyDictionary<string, string?> raw,
        CancellationToken cancellationToken)
    {
        var args = ResolveArgs(report, raw);
        if (args.IsFailure)
        {
            return args.Error;
        }

        var data = await source.RunAsync(report.Code, args.Value, cancellationToken);
        if (data.IsFailure)
        {
            return data.Error;
        }

        if (data.Value.Rows.Count > _options.MaxRows)
        {
            return ReportingErrors.TooManyRows(_options.MaxRows);
        }

        var width = report.Columns.Count;
        if (data.Value.Rows.Any(r => r.Count != width) || data.Value.Totals is { } t && t.Count != width)
        {
            return ReportingErrors.BadShape(report.Code);
        }

        return (args.Value, data.Value);
    }

    /// <summary>
    /// Checks and converts raw parameter text. Dates take yyyy-MM-dd or a token that moves with the calendar (handy for
    /// schedules): @today, @yesterday, @monthStart, @monthEnd, @prevMonthStart, @prevMonthEnd, @yearStart, @prevYearEnd.
    /// Numbers take @year and @month (this month), @prevMonthYear and @prevMonth (the month before), @prevYear.
    /// </summary>
    public Result<ReportArgs> ResolveArgs(ReportDefinition report, IReadOnlyDictionary<string, string?> raw)
    {
        var known = report.Parameters.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        if (raw.Keys.FirstOrDefault(k => !known.ContainsKey(k)) is { } unknown)
        {
            return ReportingErrors.Parameter(unknown, $"Report '{report.Code}' has no parameter '{unknown}'.");
        }

        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in report.Parameters)
        {
            var text = raw.FirstOrDefault(kv => string.Equals(kv.Key, p.Name, StringComparison.OrdinalIgnoreCase)).Value?.Trim();
            if (string.IsNullOrEmpty(text))
            {
                if (p.Required)
                {
                    return ReportingErrors.Parameter(p.Name, $"{p.Label} is required.");
                }

                values[p.Name] = null;
                continue;
            }

            object? value = p.Type switch
            {
                ReportParameterType.Date => ParseDate(text),
                ReportParameterType.Number => ParseNumber(text),
                ReportParameterType.Boolean => bool.TryParse(text, out var b) ? b : null,
                _ => text.Length <= 200 ? text : null,
            };
            if (value is null)
            {
                return ReportingErrors.Parameter(p.Name, $"{p.Label} is not a valid {p.Type.ToString().ToLowerInvariant()}.");
            }

            values[p.Name] = value;
        }

        return new ReportArgs(values);
    }

    private decimal? ParseNumber(string text)
    {
        var today = clock.Today;
        var before = today.AddMonths(-1);
        return text.ToLowerInvariant() switch
        {
            "@year" => today.Year,
            "@month" => today.Month,
            "@prevmonthyear" => before.Year,
            "@prevmonth" => before.Month,
            "@prevyear" => today.Year - 1,
            _ => decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : null,
        };
    }

    private DateOnly? ParseDate(string text)
    {
        var today = clock.Today;
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        return text.ToLowerInvariant() switch
        {
            "@today" => today,
            "@yesterday" => today.AddDays(-1),
            "@monthstart" => monthStart,
            "@monthend" => monthStart.AddMonths(1).AddDays(-1),
            "@prevmonthstart" => monthStart.AddMonths(-1),
            "@prevmonthend" => monthStart.AddDays(-1),
            "@yearstart" => new DateOnly(today.Year, 1, 1),
            "@prevyearend" => new DateOnly(today.Year - 1, 12, 31),
            _ => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null,
        };
    }

    private IReportEngine? Engine(string? format) => engines.FirstOrDefault(e => string.Equals(e.Format, format?.Trim(), StringComparison.OrdinalIgnoreCase));

    private async Task<ReportRun?> VisibleRunAsync(Guid id, CancellationToken cancellationToken) =>
        await store.GetRunAsync(id, cancellationToken) is { } run && (run.RequestedBy == user.UserName || user.HasPermission(ViewAllRuns)) ? run : null;

    private static string Json(IReadOnlyDictionary<string, string?> raw) => JsonSerializer.Serialize(raw);

    private static Dictionary<string, string?> Params(string json) => JsonSerializer.Deserialize<Dictionary<string, string?>>(json) ?? [];

    private static ReportRunDto ToDto(ReportRun r) =>
        new(r.Id, r.ReportCode, r.Format, Params(r.ParametersJson), r.ScheduleId, r.RequestedBy, r.Status, r.RowCount, r.Error, r.FileName, r.ContentType, r.SizeBytes,
            r.Sha256, r.StartedAt, r.FinishedAt);

    private static ScheduleDto ToDto(ReportSchedule s) =>
        new(s.Id, s.Name, s.ReportCode, s.Format, Params(s.ParametersJson), s.Frequency, s.TimeOfDayUtc, s.DayOfWeek, s.DayOfMonth, s.Owner, s.IsActive, s.NextRunAt,
            s.LastRunAt, s.LastRunId);
}
