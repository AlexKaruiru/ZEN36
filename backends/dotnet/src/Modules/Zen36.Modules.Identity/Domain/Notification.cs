using Zen36.SharedKernel;

namespace Zen36.Modules.Identity.Domain;

/// <summary>What a person can choose for: each on its own.</summary>
public enum NotificationCategory
{
    /// <summary>Something waits for their approval.</summary>
    Approvals = 1,

    /// <summary>What they entered was approved, rejected or sent back.</summary>
    Decisions = 2,

    /// <summary>A date is near or past.</summary>
    Reminders = 3,

    /// <summary>Something happened on a ticket of theirs.</summary>
    Tickets = 4,
}

public enum NotificationDelivery
{
    Off = 1,
    App = 2,
    AppAndMail = 3,
}

/// <summary>One thing told to one person. The words are the frontend's; here is what they are about.</summary>
public sealed class Notification : Entity
{
    public const string Waiting = "waiting";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
    public const string Returned = "returned";
    public const int MaxKey = 200;
    public const int MaxText = 300;
    public const int MaxRemarks = 500;

    private Notification()
    {
    }

    public Notification(string userName, string key, NotificationCategory category, string kind, string? recordType, string number, string path, DateTimeOffset now)
    {
        (UserName, Key, Category, Kind, RecordType, Number, Path, CreatedAt) = (userName, key, category, kind, recordType, Cap(number, MaxText)!, path, now);
    }

    public string UserName { get; private set; } = string.Empty;

    /// <summary>Told once per person: the same key again is the same news.</summary>
    public string Key { get; private set; } = string.Empty;

    /// <summary>The record it is about, to take it off the lists of the other checkers once one of them decided.</summary>
    public string? RecordKey { get; init; }

    public NotificationCategory Category { get; private set; }

    /// <summary>"waiting", "approved", ..., or the kind of a reminder ("tax.return").</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>As in the approval settings, e.g. "fin.ar_invoice".</summary>
    public string? RecordType { get; private set; }

    public string Number { get; private set; } = string.Empty;

    public string? Name { get => field; init => field = Cap(value, MaxText); }

    /// <summary>Who did it.</summary>
    public string? Actor { get; init; }

    public string? Remarks { get => field; init => field = Cap(value, MaxRemarks); }

    public DateOnly? Due { get; init; }

    public string Path { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    /// <summary>There is nothing left to do: decided by someone else, corrected since, or deleted.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    public bool ByMail { get; init; }

    public DateTimeOffset? MailedAt { get; private set; }

    public void Read(DateTimeOffset now) => ReadAt ??= now;

    public void Close(DateTimeOffset now) => ClosedAt ??= now;

    public void Mailed(DateTimeOffset now) => MailedAt = now;

    private static string? Cap(string? text, int max) => text?.Length > max ? text[..max] : text;
}

/// <summary>No row: <see cref="NotificationDelivery.App"/>.</summary>
public sealed class NotificationPreference
{
    private NotificationPreference()
    {
    }

    public NotificationPreference(string userName, NotificationCategory category, NotificationDelivery delivery) => (UserName, Category, Delivery) = (userName, category, delivery);

    public string UserName { get; private set; } = string.Empty;

    public NotificationCategory Category { get; private set; }

    public NotificationDelivery Delivery { get; private set; }

    public void Set(NotificationDelivery delivery) => Delivery = delivery;
}

/// <summary>Up to when the modules' changes were read. One row.</summary>
public sealed class NotificationCursor
{
    public int Id { get; init; } = 1;

    public DateTimeOffset ReadUpTo { get; set; }
}
