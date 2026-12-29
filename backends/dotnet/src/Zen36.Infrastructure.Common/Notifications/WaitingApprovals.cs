using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Infrastructure.Common.Notifications;

public interface IWaitingApprovals
{
    /// <summary>Of every module, the longest waiting first.</summary>
    /// <param name="mine">True: what the current user entered and others decide on. False: what the current user may decide on now.</param>
    Task<IReadOnlyList<WaitingApproval>> ListAsync(bool mine, CancellationToken cancellationToken);
}

/// <summary>Reads the records themselves, so it is right at once and also for what waited before notifications existed.</summary>
internal sealed class WaitingApprovals(
    IEnumerable<ModuleDbContext> contexts, ModuleRegistry registry, IEnumerable<IWaitingSource> sources, IEnumerable<IPartyNames> partyNames, ICurrentUser user) : IWaitingApprovals
{
    /// <summary>Per kind of record; whoever has more than this works through the oldest first.</summary>
    private const int MaxPerKind = 200;

    private static readonly MethodInfo Load = typeof(WaitingApprovals).GetMethod(nameof(LoadAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    public async Task<IReadOnlyList<WaitingApproval>> ListAsync(bool mine, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(user.UserName))
        {
            return [];
        }

        var notices = registry.Enabled.SelectMany(m => m.ApprovalNotices).Where(n => mine || user.HasPermission(n.Permission)).ToList();
        var waiting = new List<WaitingApproval>();
        var names = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        foreach (var db in contexts)
        {
            foreach (var notice in notices.Where(n => db.Model.FindEntityType(n.Entity) is not null))
            {
                var records = await (Task<List<ApprovableEntity>>)Load.MakeGenericMethod(notice.Entity).Invoke(null, [db, user.UserName.ToLowerInvariant(), mine, cancellationToken])!;
                foreach (var record in records.Where(notice.IsWaiting))
                {
                    var about = notice.AboutOf(record);
                    if (about is not null && notice.PartyKind is { } kind)
                    {
                        if (!names.TryGetValue(kind, out var known))
                        {
                            names[kind] = known = partyNames.FirstOrDefault() is { } source ? await source.OfAsync(kind, cancellationToken) : new Dictionary<string, string>();
                        }

                        about = known.GetValueOrDefault(about, about);
                    }

                    var (amount, currency) = notice.AmountOf(record);
                    waiting.Add(new(notice.RecordTypeOf(record), notice.NumberOf(record), about, amount, currency, notice.PathOf(record), record.Maker ?? record.CreatedBy, record.ChangedAt));
                }
            }
        }

        foreach (var source in sources)
        {
            waiting.AddRange(await source.WaitingAsync(mine, cancellationToken));
        }

        return [.. waiting.OrderBy(w => w.Since).ThenBy(w => w.Number, StringComparer.Ordinal)];
    }

    /// <summary>The same rule as <see cref="ApprovableEntity.Approve"/>: neither who entered it nor who changed it last decides.</summary>
    private static async Task<List<ApprovableEntity>> LoadAsync<T>(ModuleDbContext db, string me, bool mine, CancellationToken cancellationToken)
        where T : ApprovableEntity
    {
        var pending = db.Set<T>().AsNoTracking().IgnoreAutoIncludes().Where(r => r.Status == ApprovalStatus.Pending);
        pending = mine
            ? pending.Where(r => (r.Maker ?? r.CreatedBy)!.ToLower() == me)
            : pending.Where(r => (r.Maker == null || r.Maker.ToLower() != me) && (r.ModifiedBy ?? r.CreatedBy)!.ToLower() != me);
        return [.. await pending.OrderBy(r => r.ModifiedAt ?? r.CreatedAt).Take(MaxPerKind).ToListAsync(cancellationToken)];
    }
}
