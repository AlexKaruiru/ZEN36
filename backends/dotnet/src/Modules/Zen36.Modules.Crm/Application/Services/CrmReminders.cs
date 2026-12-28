using Zen36.Modules.Crm.Application.Interfaces;
using Zen36.Modules.Crm.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;

namespace Zen36.Modules.Crm.Application.Services;

/// <summary>Activities on their day, and customer tickets past their time (whoever has the ticket; without one, everyone who handles tickets).</summary>
public sealed class CrmReminders(ICrmRepository store, IClock clock) : IReminderSource
{
    private const int DaysAfter = 31;

    public async Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken) =>
    [
        .. (await store.ListActivitiesAsync(null, null, null, true, null, cancellationToken))
            .Where(a => a.AssignedTo is not null && a.DueOn <= today && a.DueOn >= today.AddDays(-DaysAfter))
            .Select(a => new Reminder("crm.activity", $"{a.Id}", string.Empty, a.Subject, a.DueOn!.Value, "/crm/activities", "crm.activities.manage", a.AssignedTo)),
        .. (await store.ListTicketsAsync(null, true, cancellationToken))
            .Where(t => t.ResolvedAt is null && t.IsOverdue(clock.UtcNow) && t.DueAt >= clock.UtcNow.AddDays(-DaysAfter))
            .Select(t => new Reminder("crm.ticket", $"{t.Id}", t.Number, t.Subject, DateOnly.FromDateTime(t.DueAt.UtcDateTime), $"/crm/tickets/{t.Id}", "crm.tickets.manage", t.AssignedTo)),
    ];
}
