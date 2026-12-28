using Microsoft.EntityFrameworkCore;
using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Infrastructure.Repositories.Ef;

internal sealed class EfNotificationStore(IdentityDbContext db) : INotificationStore
{
    public async Task<IReadOnlyList<Notification>> ListAsync(string userName, bool unreadOnly, int take, CancellationToken cancellationToken) =>
        await db.Notifications.AsNoTracking().Where(n => n.UserName == userName && (!unreadOnly || (n.ReadAt == null && n.ClosedAt == null)))
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id).Take(take).ToListAsync(cancellationToken);

    public Task<int> CountUnreadAsync(string userName, CancellationToken cancellationToken) =>
        db.Notifications.CountAsync(n => n.UserName == userName && n.ReadAt == null && n.ClosedAt == null, cancellationToken);

    public Task MarkReadAsync(string userName, IReadOnlyCollection<Guid>? ids, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Notifications.Where(n => n.UserName == userName && n.ReadAt == null && (ids == null || ids.Contains(n.Id)))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), cancellationToken);

    public Task<List<NotificationPreference>> PreferencesAsync(string? userName, CancellationToken cancellationToken) =>
        db.NotificationPreferences.Where(p => userName == null || p.UserName == userName).ToListAsync(cancellationToken);

    public Task<NotificationCursor?> CursorAsync(CancellationToken cancellationToken) => db.NotificationCursors.FirstOrDefaultAsync(cancellationToken);

    public async Task<HashSet<(string User, string Key)>> ToldAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken) =>
        [.. (await db.Notifications.Where(n => keys.Contains(n.Key)).Select(n => new { n.UserName, n.Key }).ToListAsync(cancellationToken)).Select(n => (n.UserName, n.Key))];

    public Task<List<Notification>> OpenWaitingAsync(IReadOnlyCollection<string> recordKeys, CancellationToken cancellationToken) =>
        db.Notifications.Where(n => n.RecordKey != null && recordKeys.Contains(n.RecordKey) && n.Kind == Notification.Waiting && n.ClosedAt == null).ToListAsync(cancellationToken);

    public Task<List<Notification>> ToMailAsync(DateTimeOffset quietSince, CancellationToken cancellationToken) =>
        db.Notifications.Where(n => n.ByMail && n.MailedAt == null && n.ReadAt == null && n.ClosedAt == null
            && !db.Notifications.Any(m => m.UserName == n.UserName && m.MailedAt > quietSince)).ToListAsync(cancellationToken);

    public Task DeleteBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken) =>
        db.Notifications.Where(n => n.CreatedAt < before).ExecuteDeleteAsync(cancellationToken);

    public void Add(object row) => db.Add(row);
}
