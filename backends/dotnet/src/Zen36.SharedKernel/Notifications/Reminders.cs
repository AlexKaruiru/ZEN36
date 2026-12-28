namespace Zen36.SharedKernel.Notifications;

/// <summary>
/// Something with a date somebody must act on. Told when it first shows up, on the day itself, and once when it is late;
/// the core remembers what it told, so a source simply gives everything that is near or late.
/// </summary>
/// <param name="Kind">e.g. "legal.contract"; the frontend has the words.</param>
/// <param name="Id">Tells it apart from others of its kind.</param>
/// <param name="Path">Its screen.</param>
/// <param name="User">Who it is for; null: everyone with <paramref name="Permission"/>.</param>
/// <param name="Permission">What a person needs to act on it. With a user: only told while they have it.</param>
public sealed record Reminder(string Kind, string Id, string Number, string Name, DateOnly Due, string Path, string Permission, string? User = null);

/// <summary>A module with dates to watch registers one. Runs in the background, with nobody signed in.</summary>
public interface IReminderSource
{
    Task<IReadOnlyList<Reminder>> DueAsync(DateOnly today, CancellationToken cancellationToken);
}
