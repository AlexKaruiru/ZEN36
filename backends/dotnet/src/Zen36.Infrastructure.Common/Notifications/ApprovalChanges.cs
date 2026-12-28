using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Infrastructure.Common.Notifications;

/// <summary>A record with approval that changed. <paramref name="Record"/> is null when it is deleted.</summary>
/// <param name="RecordKey">The same for every change of one record.</param>
public sealed record ApprovalChange(ApprovalNotice Notice, string RecordKey, ApprovableEntity? Record);

public interface IApprovalChanges
{
    /// <summary>Every record with approval that was saved since then, as it is now.</summary>
    Task<IReadOnlyList<ApprovalChange>> SinceAsync(DateTimeOffset since, CancellationToken cancellationToken);
}

/// <summary>
/// Reads them from each module's audit log. That is written in the transaction of the change itself, by either backend, so
/// nothing is missed and nothing is told that was rolled back.
/// </summary>
internal sealed class ApprovalChanges(IEnumerable<ModuleDbContext> contexts, ModuleRegistry registry) : IApprovalChanges
{
    private static readonly MethodInfo Load = typeof(ApprovalChanges).GetMethod(nameof(LoadAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    public async Task<IReadOnlyList<ApprovalChange>> SinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        var notices = registry.Enabled.SelectMany(m => m.ApprovalNotices).ToList();
        var changes = new List<ApprovalChange>();
        foreach (var db in contexts)
        {
            var own = notices.Where(n => db.Model.FindEntityType(n.Entity) is not null).ToDictionary(n => n.Entity.Name);
            if (own.Count == 0)
            {
                continue;
            }

            var changed = await db.AuditLog.Where(a => a.ChangedAt >= since && own.Keys.Contains(a.EntityType))
                .Select(a => new { a.EntityType, a.EntityId }).Distinct().ToListAsync(cancellationToken);
            foreach (var kind in changed.GroupBy(c => c.EntityType, c => c.EntityId))
            {
                var records = (await (Task<List<ApprovableEntity>>)Load.MakeGenericMethod(own[kind.Key].Entity).Invoke(null, [db, kind.ToList(), cancellationToken])!)
                    .ToDictionary(r => r.Id);
                changes.AddRange(kind.Select(id => new ApprovalChange(own[kind.Key], $"{kind.Key}:{id}", records.GetValueOrDefault(id))));
            }
        }

        return changes;
    }

    private static async Task<List<ApprovableEntity>> LoadAsync<T>(ModuleDbContext db, List<Guid> ids, CancellationToken cancellationToken)
        where T : ApprovableEntity =>
        [.. await db.Set<T>().AsNoTracking().IgnoreAutoIncludes().Where(r => ids.Contains(r.Id)).ToListAsync(cancellationToken)];
}
