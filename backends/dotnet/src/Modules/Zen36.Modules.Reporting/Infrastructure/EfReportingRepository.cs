using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Reporting.Application;
using Zen36.Modules.Reporting.Domain;

namespace Zen36.Modules.Reporting.Infrastructure;

internal sealed class EfReportingRepository(ReportingDbContext db) : IReportingRepository
{
    public void Add(ReportRun run) => db.Runs.Add(run);

    public void Add(ReportFile file) => db.Files.Add(file);

    public void Add(ReportSchedule schedule) => db.Schedules.Add(schedule);

    public Task<ReportRun?> GetRunAsync(Guid id, CancellationToken cancellationToken) =>
        db.Runs.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<ReportFile?> GetFileAsync(Guid runId, CancellationToken cancellationToken) =>
        db.Files.AsNoTracking().FirstOrDefaultAsync(f => f.Id == runId, cancellationToken);

    public async Task<IReadOnlyList<ReportRun>> ListRunsAsync(string? requestedBy, string? reportCode, int take, CancellationToken cancellationToken) =>
        await db.Runs.AsNoTracking()
            .Where(r => (requestedBy == null || r.RequestedBy == requestedBy) && (reportCode == null || r.ReportCode == reportCode))
            .OrderByDescending(r => r.StartedAt).Take(take).ToListAsync(cancellationToken);

    public Task<ReportSchedule?> GetScheduleAsync(Guid id, bool track, CancellationToken cancellationToken) =>
        (track ? db.Schedules : db.Schedules.AsNoTracking()).FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ReportSchedule>> ListSchedulesAsync(string? owner, CancellationToken cancellationToken) =>
        await db.Schedules.AsNoTracking().Where(s => owner == null || s.Owner == owner).OrderBy(s => s.Name).Take(1000).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ReportSchedule>> DueSchedulesAsync(DateTimeOffset now, int take, CancellationToken cancellationToken) =>
        await db.Schedules.AsNoTracking().Where(s => s.IsActive && s.NextRunAt <= now).OrderBy(s => s.NextRunAt).Take(take).ToListAsync(cancellationToken);

    public async Task<bool> TryClaimAsync(Guid scheduleId, DateTimeOffset expectedNextRunAt, DateTimeOffset nextRunAt, CancellationToken cancellationToken) =>
        await db.Schedules.Where(s => s.Id == scheduleId && s.IsActive && s.NextRunAt == expectedNextRunAt)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.NextRunAt, nextRunAt), cancellationToken) == 1;

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);
}
