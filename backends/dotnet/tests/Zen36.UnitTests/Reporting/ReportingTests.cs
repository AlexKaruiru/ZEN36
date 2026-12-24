using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Reporting;
using Zen36.Modules.Reporting.Application;
using Zen36.Modules.Reporting.Application.Engines;
using Zen36.Modules.Reporting.Application.Services;
using Zen36.Modules.Reporting.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.UnitTests.Reporting;

public sealed class ReportingTests
{
    private static CancellationToken Ct => CancellationToken.None;

    private readonly Clock _clock = new() { UtcNow = new DateTimeOffset(2026, 12, 21, 9, 30, 0, TimeSpan.Zero) };
    private readonly Store _store = new();
    private readonly Owners _owners = new();
    private readonly Source _source = new();

    private ReportService Service(string name, params string[] permissions) =>
        new([_source], Engines(), _store, _owners, new User(name, permissions), _clock, Options.Create(new ReportingOptions { PreviewRows = 2 }), NullLogger<ReportService>.Instance);

    private static IReportEngine[] Engines() =>
        [.. typeof(ReportingModule).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(IReportEngine).IsAssignableFrom(t)).Select(t => (IReportEngine)Activator.CreateInstance(t)!)];

    [Fact]
    public async Task Catalogue_and_runs_follow_the_report_permission()
    {
        Assert.Empty(Service("ann").Catalogue());
        var denied = await Service("ann").PreviewAsync("test.sales", new(new() { ["from"] = "2026-12-01" }), Ct);
        Assert.Equal(ErrorType.Forbidden, denied.Error.Type);
        Assert.Equal(ErrorType.NotFound, Service("ann", "test.view").Get("nope.report").Error.Type);

        var preview = await Service("ann", "test.view").PreviewAsync("test.sales", new(new() { ["from"] = "2026-12-01" }), Ct);
        Assert.Single(Service("ann", "test.view").Catalogue());
        Assert.Equal(3, preview.Value.TotalRows);
        Assert.Equal(2, preview.Value.Rows.Count);
        Assert.True(preview.Value.Truncated);
    }

    [Fact]
    public void Parameters_are_checked_and_date_tokens_resolve()
    {
        var svc = Service("ann", "test.view");
        var report = _source.Reports[0];
        Assert.Equal(ErrorType.Validation, svc.ResolveArgs(report, new Dictionary<string, string?>()).Error.Type);
        Assert.Equal(ErrorType.Validation, svc.ResolveArgs(report, new Dictionary<string, string?> { ["from"] = "21/12/2026" }).Error.Type);
        Assert.Equal(ErrorType.Validation, svc.ResolveArgs(report, new Dictionary<string, string?> { ["from"] = "@today", ["branch"] = "x" }).Error.Type);

        Assert.Equal(new DateOnly(2026, 11, 1), svc.ResolveArgs(report, new Dictionary<string, string?> { ["from"] = "@prevMonthStart" }).Value.Date("from"));
        Assert.Equal(new DateOnly(2026, 11, 30), svc.ResolveArgs(report, new Dictionary<string, string?> { ["from"] = "@prevMonthEnd" }).Value.Date("from"));
        Assert.Equal(12.5m, svc.ResolveArgs(report, new Dictionary<string, string?> { ["from"] = "@today", ["min"] = "12.5" }).Value.Number("min"));

        _clock.UtcNow = new DateTimeOffset(2027, 1, 5, 6, 0, 0, TimeSpan.Zero); // the month before is last year's
        decimal? Min(string text) => svc.ResolveArgs(report, new Dictionary<string, string?> { ["from"] = "@today", ["min"] = text }).Value.Number("min");
        Assert.Equal([12m, 2026m, 1m, 2027m, 2026m], new[] { Min("@prevMonth"), Min("@prevMonthYear"), Min("@month"), Min("@year"), Min("@prevYear") });
    }

    [Fact]
    public async Task Export_escapes_csv_and_html_and_stores_the_run_for_its_owner_only()
    {
        var csv = await Service("ann", "test.view").ExportAsync("test.sales", new("csv", new() { ["from"] = "2026-12-01" }), Ct);
        Assert.Equal(ReportRunStatus.Succeeded, csv.Value.Status);
        Assert.Equal(64, csv.Value.Sha256!.Length);
        var text = Encoding.UTF8.GetString(_store.Files[csv.Value.Id].Content);
        Assert.Contains("'=HYPERLINK(1)", text);
        Assert.Contains("\"Smith, \"\"J\"\"\"", text);
        Assert.Contains("-5.25", text);
        Assert.DoesNotContain("'-5.25", text);

        var html = await Service("ann", "test.view").ExportAsync("test.sales", new("html", new() { ["from"] = "2026-12-01" }), Ct);
        var page = Encoding.UTF8.GetString(_store.Files[html.Value.Id].Content);
        Assert.Contains("&lt;script&gt;", page);
        Assert.DoesNotContain("<script>", page);
        Assert.Contains("<td class=\"n\">10.00</td><td>01 Dec 2026</td>", page);
        Assert.Contains("From: 2026-12-01", page);

        Assert.Equal(ErrorType.Validation, (await Service("ann", "test.view").ExportAsync("test.sales", new("pdf", new() { ["from"] = "2026-12-01" }), Ct)).Error.Type);
        Assert.Equal(ErrorType.NotFound, (await Service("bob", "test.view").GetFileAsync(csv.Value.Id, Ct)).Error.Type);
        Assert.True((await Service("audit", ReportService.ViewAllRuns).GetFileAsync(csv.Value.Id, Ct)).IsSuccess);
        Assert.Equal(2, (await Service("ann").ListRunsAsync(null, null, Ct)).Count);
    }

    [Fact]
    public void Schedules_compute_the_next_slot_in_utc()
    {
        var now = _clock.UtcNow;
        var daily = ReportSchedule.Create("d", "test.sales", "csv", "{}", ScheduleFrequency.Daily, new TimeOnly(6, 0), null, null, "ann", now).Value;
        Assert.Equal(new DateTimeOffset(2026, 12, 22, 6, 0, 0, TimeSpan.Zero), daily.NextRunAt);
        var weekly = ReportSchedule.Create("w", "test.sales", "csv", "{}", ScheduleFrequency.Weekly, new TimeOnly(10, 0), DayOfWeek.Monday, null, "ann", now).Value;
        Assert.Equal(new DateTimeOffset(2026, 12, 21, 10, 0, 0, TimeSpan.Zero), weekly.NextRunAt);
        var monthly = ReportSchedule.Create("m", "test.sales", "csv", "{}", ScheduleFrequency.Monthly, new TimeOnly(0, 0), null, 1, "ann", now).Value;
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), monthly.NextRunAt);
        Assert.True(ReportSchedule.Create("x", "test.sales", "csv", "{}", ScheduleFrequency.Monthly, new TimeOnly(0, 0), null, 31, "ann", now).IsFailure);
    }

    [Fact]
    public async Task Due_schedules_run_once_with_the_owners_permissions()
    {
        var created = await Service("ann", "test.view", ReportService.ManageSchedules).CreateScheduleAsync(
            new("Daily sales", "test.sales", "csv", new() { ["from"] = "@yesterday" }, ScheduleFrequency.Daily, new TimeOnly(6, 0), null, null), Ct);
        Assert.Equal("ann", created.Value.Owner);

        _owners.Grants["ann"] = ["test.view"];
        _clock.UtcNow = new DateTimeOffset(2026, 12, 22, 6, 1, 0, TimeSpan.Zero);
        var system = Service("system:report-scheduler", "*");
        Assert.Equal(1, await system.RunDueSchedulesAsync(Ct));
        Assert.Equal(0, await system.RunDueSchedulesAsync(Ct));
        var run = Assert.Single(_store.Runs);
        Assert.Equal(("ann", ReportRunStatus.Succeeded, "2026-12-21"), (run.RequestedBy, run.Status, _source.LastFrom?.ToString("yyyy-MM-dd")));
        Assert.Equal(new DateTimeOffset(2026, 12, 23, 6, 0, 0, TimeSpan.Zero), _store.Schedules[0].NextRunAt);

        Assert.Contains("2026-12-21", run.ParametersJson); // the day it used, not "@yesterday"

        _owners.Units["ann"] = ["NRB"];
        _clock.UtcNow = new DateTimeOffset(2026, 12, 23, 6, 1, 0, TimeSpan.Zero);
        Assert.Equal(1, await system.RunDueSchedulesAsync(Ct));
        Assert.Equal(["NRB"], _source.LastUnits); // sees what its owner may see, no more
        Assert.Null(SystemActor.Current);

        _owners.Grants.Remove("ann"); // the account was closed
        _clock.UtcNow = new DateTimeOffset(2026, 12, 24, 6, 1, 0, TimeSpan.Zero);
        Assert.Equal(1, await system.RunDueSchedulesAsync(Ct));
        Assert.Equal(ReportRunStatus.Failed, _store.Runs[^1].Status);

        _owners.Grants["ann"] = [];
        _clock.UtcNow = new DateTimeOffset(2026, 12, 25, 6, 1, 0, TimeSpan.Zero);
        Assert.Equal(1, await system.RunDueSchedulesAsync(Ct));
        Assert.Equal(ReportRunStatus.Failed, _store.Runs[^1].Status);
        Assert.Equal(_store.Runs[^1].Id, _store.Schedules[0].LastRunId);
    }

    [Fact]
    public async Task Only_the_owner_changes_a_schedule()
    {
        var ann = Service("ann", "test.view", ReportService.ManageSchedules);
        var id = (await ann.CreateScheduleAsync(new("Daily", "test.sales", "csv", new() { ["from"] = "@today" }, ScheduleFrequency.Daily, new TimeOnly(6, 0), null, null), Ct)).Value.Id;
        var weekly = new UpdateScheduleRequest("Weekly", new() { ["from"] = "@monthStart" }, ScheduleFrequency.Weekly, new TimeOnly(5, 0), DayOfWeek.Friday, null);
        Assert.Equal(ErrorType.NotFound, (await Service("audit", "test.view", ReportService.ViewAllRuns).UpdateScheduleAsync(id, weekly, Ct)).Error.Type);
        Assert.Equal(ErrorType.Validation, (await ann.UpdateScheduleAsync(id, weekly with { DayOfWeek = null }, Ct)).Error.Type);

        var changed = (await ann.UpdateScheduleAsync(id, weekly, Ct)).Value;
        Assert.Equal(("Weekly", "@monthStart", new DateTimeOffset(2026, 12, 25, 5, 0, 0, TimeSpan.Zero)), (changed.Name, changed.Parameters["from"], changed.NextRunAt));
    }

    private sealed class Source : IReportSource
    {
        public DateOnly? LastFrom { get; private set; }

        public IReadOnlyCollection<string>? LastUnits { get; private set; }

        public IReadOnlyList<ReportDefinition> Reports { get; } =
        [
            new("test.sales", "Sales", "test", "test.view", "Test",
                [new("from", "From", ReportParameterType.Date, Required: true), new("min", "Minimum", ReportParameterType.Number)],
                [new("name", "Name"), new("amount", "Amount", ReportColumnType.Money), new("on", "On", ReportColumnType.Date)]),
        ];

        public Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
        {
            LastFrom = args.Date("from");
            LastUnits = SystemActor.OrgUnits;
            return Task.FromResult<Result<ReportDataset>>(new ReportDataset(
                [["=HYPERLINK(1)", 10m, new DateOnly(2026, 12, 1)], ["Smith, \"J\"", -5.25m, null], ["<script>", 0m, null]],
                [null, 4.75m, null]));
        }
    }

    private sealed class Store : IReportingRepository
    {
        public List<ReportRun> Runs { get; } = [];

        public Dictionary<Guid, ReportFile> Files { get; } = [];

        public List<ReportSchedule> Schedules { get; } = [];

        public void Add(ReportRun run) => Runs.Add(run);

        public void Add(ReportFile file) => Files[file.Id] = file;

        public void Add(ReportSchedule schedule) => Schedules.Add(schedule);

        public Task<ReportRun?> GetRunAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Runs.FirstOrDefault(r => r.Id == id));

        public Task<ReportFile?> GetFileAsync(Guid runId, CancellationToken cancellationToken) => Task.FromResult(Files.GetValueOrDefault(runId));

        public Task<IReadOnlyList<ReportRun>> ListRunsAsync(string? requestedBy, string? reportCode, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ReportRun>>([.. Runs.Where(r => requestedBy == null || r.RequestedBy == requestedBy).Take(take)]);

        public Task<ReportSchedule?> GetScheduleAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Schedules.FirstOrDefault(s => s.Id == id));

        public Task<IReadOnlyList<ReportSchedule>> ListSchedulesAsync(string? owner, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ReportSchedule>>([.. Schedules.Where(s => owner == null || s.Owner == owner)]);

        public Task<IReadOnlyList<ReportSchedule>> DueSchedulesAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ReportSchedule>>([.. Schedules.Where(s => s.IsActive && s.NextRunAt <= now).Take(take)]);

        // The fake shares one object, so the claim moves next_run_at the way the SQL UPDATE would.
        public Task<bool> TryClaimAsync(Guid scheduleId, DateTimeOffset expectedNextRunAt, DateTimeOffset nextRunAt, CancellationToken cancellationToken)
        {
            var s = Schedules.First(x => x.Id == scheduleId);
            if (s.NextRunAt != expectedNextRunAt)
            {
                return Task.FromResult(false);
            }

            s.MarkRan(s.LastRunId ?? Guid.Empty, s.LastRunAt ?? default, nextRunAt);
            return Task.FromResult(true);
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class Owners : IUserPermissionSource
    {
        public Dictionary<string, IReadOnlyCollection<string>> Grants { get; } = [];

        public Dictionary<string, IReadOnlyCollection<string>> Units { get; } = [];

        public Task<IReadOnlyCollection<string>?> GetOrgUnitsAsync(string userName, CancellationToken cancellationToken) => Task.FromResult(Units.GetValueOrDefault(userName));

        public Task<IReadOnlyCollection<string>?> GetPermissionsAsync(string userName, CancellationToken cancellationToken) =>
            Task.FromResult(Grants.GetValueOrDefault(userName));
    }

    private sealed class User(string name, params string[] permissions) : ICurrentUser
    {
        public string? UserName => name;

        public bool HasPermission(string permission) => permissions.Contains("*") || permissions.Contains(permission);
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow { get; set; }
    }
}
