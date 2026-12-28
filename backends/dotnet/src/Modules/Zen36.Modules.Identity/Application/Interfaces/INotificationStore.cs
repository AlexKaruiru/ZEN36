using Zen36.Modules.Identity.Domain;

namespace Zen36.Modules.Identity.Application.Interfaces;

public interface INotificationStore
{
    Task<IReadOnlyList<Notification>> ListAsync(string userName, bool unreadOnly, int take, CancellationToken cancellationToken);

    /// <summary>Neither read nor closed.</summary>
    Task<int> CountUnreadAsync(string userName, CancellationToken cancellationToken);

    /// <param name="ids">Null: all of them.</param>
    Task MarkReadAsync(string userName, IReadOnlyCollection<Guid>? ids, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Tracked. Without a name: everybody's.</summary>
    Task<List<NotificationPreference>> PreferencesAsync(string? userName, CancellationToken cancellationToken);

    /// <summary>Tracked; null before the first run.</summary>
    Task<NotificationCursor?> CursorAsync(CancellationToken cancellationToken);

    /// <summary>(user, key) of those told already.</summary>
    Task<HashSet<(string User, string Key)>> ToldAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    /// <summary>Tracked: still open requests to approve these records.</summary>
    Task<List<Notification>> OpenWaitingAsync(IReadOnlyCollection<string> recordKeys, CancellationToken cancellationToken);

    /// <summary>Tracked: to be mailed, not read or closed meanwhile; only of people who got no mail since <paramref name="quietSince"/>.</summary>
    Task<List<Notification>> ToMailAsync(DateTimeOffset quietSince, CancellationToken cancellationToken);

    Task DeleteBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken);

    void Add(object row);
}
