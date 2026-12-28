using Zen36.Modules.Identity.Application.Interfaces;
using Zen36.Modules.Identity.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Application.Services;

public sealed record NotificationDto(
    Guid Id, NotificationCategory Category, string Kind, string? RecordType, string Number, string? Name, string? Actor, string? Remarks, DateOnly? Due, string Path,
    DateTimeOffset CreatedAt, DateTimeOffset? ReadAt, DateTimeOffset? ClosedAt);

public sealed record NotificationCountDto(int Unread);

/// <summary>Ids null: all of them.</summary>
public sealed record MarkReadRequest(IReadOnlyList<Guid>? Ids = null);

/// <summary>MailTo null: the user has no address, or the server cannot send mail.</summary>
public sealed record NotificationPreferencesDto(NotificationDelivery Approvals, NotificationDelivery Decisions, NotificationDelivery Reminders, NotificationDelivery Tickets, string? MailTo);

public sealed record NotificationPreferencesRequest(NotificationDelivery Approvals, NotificationDelivery Decisions, NotificationDelivery Reminders, NotificationDelivery Tickets);

/// <summary>The signed-in user's own notifications.</summary>
public sealed class NotificationService(
    INotificationStore store, IIdentityRepository identity, IIdentityUnitOfWork unitOfWork, MailService mail, ICurrentUser currentUser, IClock clock)
{
    private string User => (currentUser.UserName ?? string.Empty).ToLowerInvariant();

    public async Task<IReadOnlyList<NotificationDto>> ListAsync(bool unread, int? take, CancellationToken cancellationToken) =>
        [.. (await store.ListAsync(User, unread, Math.Clamp(take ?? 200, 1, 500), cancellationToken)).Select(n => new NotificationDto(
            n.Id, n.Category, n.Kind, n.RecordType, n.Number, n.Name, n.Actor, n.Remarks, n.Due, n.Path, n.CreatedAt, n.ReadAt, n.ClosedAt))];

    public async Task<NotificationCountDto> CountAsync(CancellationToken cancellationToken) => new(await store.CountUnreadAsync(User, cancellationToken));

    public async Task<NotificationCountDto> MarkReadAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken)
    {
        await store.MarkReadAsync(User, ids, clock.UtcNow, cancellationToken);
        return await CountAsync(cancellationToken);
    }

    public async Task<NotificationPreferencesDto> PreferencesAsync(CancellationToken cancellationToken)
    {
        var mine = (await store.PreferencesAsync(User, cancellationToken)).ToDictionary(p => p.Category, p => p.Delivery);
        NotificationDelivery Of(NotificationCategory c) => mine.GetValueOrDefault(c, NotificationDelivery.App);
        var address = mail.Setup().Ready ? (await identity.FindUserAsync(User, cancellationToken))?.Email : null;
        return new(Of(NotificationCategory.Approvals), Of(NotificationCategory.Decisions), Of(NotificationCategory.Reminders), Of(NotificationCategory.Tickets), string.IsNullOrWhiteSpace(address) ? null : address);
    }

    public async Task<Result<NotificationPreferencesDto>> SetPreferencesAsync(NotificationPreferencesRequest r, CancellationToken cancellationToken)
    {
        var wanted = new[] { (NotificationCategory.Approvals, r.Approvals), (NotificationCategory.Decisions, r.Decisions), (NotificationCategory.Reminders, r.Reminders), (NotificationCategory.Tickets, r.Tickets) };
        if (wanted.Any(w => !Enum.IsDefined(w.Item2)))
        {
            return Error.Validation("iam.notification_delivery", "Choose Off, App or AppAndMail.");
        }

        var mine = await store.PreferencesAsync(User, cancellationToken);
        foreach (var (category, delivery) in wanted)
        {
            if (mine.FirstOrDefault(p => p.Category == category) is { } p)
            {
                p.Set(delivery);
            }
            else
            {
                store.Add(new NotificationPreference(User, category, delivery));
            }
        }

        // Two saves at once: the other one was just as much this user's choice.
        await unitOfWork.TrySaveChangesAsync(cancellationToken);
        return await PreferencesAsync(cancellationToken);
    }
}
