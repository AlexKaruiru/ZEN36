using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Desk.Domain;

public static class DeskErrors
{
    public static readonly Error Busy = Error.Conflict("desk.busy", "Someone else changed this just now. Look at it again.");

    public static readonly Error NoWorkingHours = Error.Rule("desk.no_working_hours", "No working hours are set up, so nothing can be due.");

    public static Error Invalid(string message) => Error.Validation("desk.invalid", message);

    public static Error NotFound(string what) => Error.NotFound("desk.not_found", $"{what} was not found.");

    public static Error Exists(string what) => Error.Conflict("desk.exists", $"{what} already exists.");

    public static Error NotAllowed(string message) => Error.Forbidden("desk.not_allowed", message);

    public static Error Status(string number, TicketStatus status) => Error.Rule("desk.status", $"Ticket {number} is {status}: that is not possible now.");

    internal static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

    internal static string? Opt(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>User names are kept as the core has them.</summary>
    internal static string? User(string? value) => Opt(value)?.ToLowerInvariant();
}

public enum Severity
{
    Low = 1,
    Normal = 2,
    High = 3,
    Critical = 4,
}

public enum TicketStatus
{
    Open = 1,
    InProgress = 2,
    Resolved = 3,
    Closed = 4,

    /// <summary>Solved, and being checked. It does not close by itself.</summary>
    Testing = 5,
}

public enum TicketEventKind
{
    Created = 1,
    Edited = 2,
    Assigned = 3,
    Started = 4,
    Commented = 5,
    FileAdded = 6,
    FileRemoved = 7,
    AnswerLate = 8,
    Escalated = 9,
    Resolved = 10,
    Reopened = 11,
    Closed = 12,
    Deleted = 13,

    /// <summary>To another stage without any of the above.</summary>
    Moved = 14,
}

/// <summary>What a ticket is about, and who hears when one is late or belongs to nobody.</summary>
public sealed class TicketCategory : AuditableEntity
{
    private TicketCategory() { } // EF Core

    public string Name { get; private set; } = string.Empty;

    public string EscalateTo { get; private set; } = string.Empty;

    public bool IsActive { get; private set; } = true;

    public static Result<TicketCategory> Create(string? name, string? escalateTo)
    {
        var category = new TicketCategory();
        return category.Change(name, escalateTo, true) is { IsFailure: true } bad ? bad.Error : category;
    }

    public Result Change(string? name, string? escalateTo, bool isActive)
    {
        if (!DeskErrors.Text(name, 100) || !DeskErrors.Text(escalateTo, 100))
        {
            return DeskErrors.Invalid("A category needs a name of up to 100 characters and a person to escalate to.");
        }

        (Name, EscalateTo, IsActive) = (name!.Trim(), DeskErrors.User(escalateTo)!, isActive);
        return Result.Success();
    }
}

/// <summary>What a severity means and how much working time it allows.</summary>
public sealed class SeverityLevel : AuditableEntity
{
    public const int MaxHours = 2000;

    private SeverityLevel() { } // EF Core

    public SeverityLevel(Severity severity, string meaning, int answerHours, int resolveHours) =>
        (Severity, Meaning, AnswerHours, ResolveHours) = (severity, meaning, answerHours, resolveHours);

    public Severity Severity { get; private set; }

    public string Meaning { get; private set; } = string.Empty;

    /// <summary>Until the assignee starts or replies.</summary>
    public int AnswerHours { get; private set; }

    /// <summary>Until it is solved; then it is late and escalated.</summary>
    public int ResolveHours { get; private set; }

    public Result Change(string? meaning, int answerHours, int resolveHours)
    {
        if (!DeskErrors.Text(meaning, 300) || answerHours < 1 || resolveHours < answerHours || resolveHours > MaxHours)
        {
            return DeskErrors.Invalid($"{Severity}: say what it means, and give hours from 1 to {MaxHours}, solving not before answering.");
        }

        (Meaning, AnswerHours, ResolveHours) = (meaning!.Trim(), answerHours, resolveHours);
        return Result.Success();
    }
}

/// <summary>What a stage means, whatever a client calls it: the deadlines, the news and the figures go by this.</summary>
public enum StageKind
{
    New = 1,
    Assigned = 2,
    InProgress = 3,
    Reopened = 4,
    Solved = 5,
    Testing = 6,
    Closed = 7,
}

/// <summary>A step tickets go through, under the client's own name.</summary>
public sealed class TicketStage : AuditableEntity
{
    public const int MaxName = 60;

    private TicketStage() { } // EF Core

    public TicketStage(string name, StageKind kind, int position, bool isActive = true) =>
        (Name, Kind, Position, IsActive) = (name, kind, position, isActive);

    public string Name { get; private set; } = string.Empty;

    /// <summary>Never changes: tickets stand here because of it.</summary>
    public StageKind Kind { get; private set; }

    public int Position { get; private set; }

    /// <summary>Out of use, tickets that stand here can only leave.</summary>
    public bool IsActive { get; private set; } = true;

    public TicketStatus Status => Kind switch
    {
        StageKind.New or StageKind.Assigned => TicketStatus.Open,
        StageKind.InProgress or StageKind.Reopened => TicketStatus.InProgress,
        StageKind.Solved => TicketStatus.Resolved,
        StageKind.Testing => TicketStatus.Testing,
        _ => TicketStatus.Closed,
    };

    public void Change(string name, int position, bool isActive) => (Name, Position, IsActive) = (name, position, isActive);
}

/// <summary>A task one member of staff gives to another. Every step leaves an event.</summary>
public sealed class Ticket : SoftDeletableEntity
{
    public const int MaxTitle = 200;
    public const int MaxText = 5000;

    private readonly List<TicketEvent> _events = [];
    private readonly List<TicketComment> _comments = [];
    private readonly List<TicketFile> _files = [];

    private Ticket() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public Guid CategoryId { get; private set; }

    public Severity Severity { get; private set; }

    public TicketStatus Status { get; private set; } = TicketStatus.Open;

    public Guid StageId { get; private set; }

    public DateTimeOffset StageSince { get; private set; }

    public string? AssignedTo { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset AnswerBy { get; private set; }

    public DateTimeOffset DueAt { get; private set; }

    public DateTimeOffset? AnsweredAt { get; private set; }

    public string? AnsweredBy { get; private set; }

    /// <summary>Working minutes it took, counted then: later changes of the working hours do not change a past figure.</summary>
    public int? AnswerMinutes { get; private set; }

    /// <summary>When the late answer was noticed.</summary>
    public DateTimeOffset? AnswerLateAt { get; private set; }

    public DateTimeOffset? EscalatedAt { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Who had it when it was solved: it counts for them.</summary>
    public string? ResolvedBy { get; private set; }

    public string? Resolution { get; private set; }

    public int? ResolveMinutes { get; private set; }

    public int ReopenCount { get; private set; }

    /// <summary>Of two changes at the same moment one is refused.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<TicketEvent> Events => _events;

    public IReadOnlyList<TicketComment> Comments => _comments;

    public IReadOnlyList<TicketFile> Files => _files;

    public bool IsOpen => Status is TicketStatus.Open or TicketStatus.InProgress;

    public bool IsLate(DateTimeOffset now) => (ResolvedAt ?? now) > DueAt;

    public static Result<Ticket> Create(string number, string? title, string? description, Guid categoryId, SeverityLevel level, string? assignedTo, string by, DateTimeOffset now, WorkingCalendar calendar, TicketStage stage)
    {
        var ticket = new Ticket { Number = number, OpenedAt = now, CategoryId = categoryId, AssignedTo = DeskErrors.User(assignedTo) };
        if (ticket.SetText(title, description) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        if (!calendar.HasHours)
        {
            return DeskErrors.NoWorkingHours;
        }

        ticket.Enter(stage, now);
        ticket.SetDeadlines(level, calendar, now);
        ticket.Log(TicketEventKind.Created, by, now, to: ticket.AssignedTo);
        return ticket;
    }

    public Result Edit(string? title, string? description, Guid categoryId, SeverityLevel level, string by, DateTimeOffset now, WorkingCalendar calendar)
    {
        if (!IsOpen)
        {
            return DeskErrors.Status(Number, Status);
        }

        var (oldSeverity, before) = (Severity, (Title, Description, CategoryId));
        if (SetText(title, description) is { IsFailure: true } bad)
        {
            return bad;
        }

        CategoryId = categoryId;
        if (level.Severity != oldSeverity)
        {
            if (!calendar.HasHours)
            {
                return DeskErrors.NoWorkingHours;
            }

            SetDeadlines(level, calendar, now);
            Log(TicketEventKind.Edited, by, now, oldSeverity.ToString(), Severity.ToString());
        }
        else if (before != (Title, Description, CategoryId))
        {
            Log(TicketEventKind.Edited, by, now);
        }

        return Result.Success();
    }

    /// <param name="stage">Where it goes while it is not solved: the next person has not started. In testing it stays, and the next person tests.</param>
    public Result Assign(string? to, string? note, string by, DateTimeOffset now, TicketStage stage)
    {
        if (!IsOpen && Status != TicketStatus.Testing)
        {
            return DeskErrors.Status(Number, Status);
        }

        var who = DeskErrors.User(to);
        if (who is null || who.Length > 100 || who == AssignedTo || note?.Trim().Length > TicketEvent.MaxNote)
        {
            return DeskErrors.Invalid("Choose someone else than who has it now; a note has up to 500 characters.");
        }

        Log(TicketEventKind.Assigned, by, now, AssignedTo, who, DeskErrors.Opt(note));
        AssignedTo = who;
        if (IsOpen)
        {
            Enter(stage, now);
        }

        return Result.Success();
    }

    /// <summary>Whether a ticket like this one can come to such a stage at all; who may do it is asked elsewhere.</summary>
    public bool CanGoTo(StageKind kind) => Status switch
    {
        TicketStatus.Closed => false,
        TicketStatus.Resolved or TicketStatus.Testing => kind is not (StageKind.New or StageKind.Assigned),
        TicketStatus.Open when kind is StageKind.New => AssignedTo is null,
        TicketStatus.Open when kind is StageKind.Assigned or StageKind.InProgress => AssignedTo is not null,
        _ => kind is StageKind.InProgress or StageKind.Solved or StageKind.Testing,
    };

    /// <summary>To another stage. What that does follows from what the two stages mean.</summary>
    public Result Move(TicketStage from, TicketStage to, string? text, string by, DateTimeOffset now, WorkingCalendar calendar)
    {
        if (!to.IsActive || to.Id == StageId || !CanGoTo(to.Kind))
        {
            return DeskErrors.Status(Number, Status);
        }

        var kind = TicketEventKind.Moved;
        var solves = to.Status is TicketStatus.Resolved or TicketStatus.Testing;
        if (IsOpen && solves)
        {
            if (!DeskErrors.Text(text, MaxText))
            {
                return DeskErrors.Invalid($"Say what was done, in up to {MaxText} characters.");
            }

            AssignedTo ??= by;
            Answer(AssignedTo, now, calendar);
            (Resolution, ResolvedAt, ResolvedBy, ResolveMinutes) = (text!.Trim(), now, AssignedTo, Minutes(calendar, now));
            kind = TicketEventKind.Resolved;
        }
        else if (text?.Trim().Length > TicketEvent.MaxNote)
        {
            return DeskErrors.Invalid($"A note has up to {TicketEvent.MaxNote} characters.");
        }
        else if (!IsOpen && to.Status == TicketStatus.InProgress)
        {
            // Not solved after all: back to who solved it, not to who tested it. The deadline stays: time went on.
            if (string.IsNullOrWhiteSpace(text))
            {
                return DeskErrors.Invalid($"Say what is still wrong, in up to {TicketEvent.MaxNote} characters.");
            }

            (AssignedTo, Resolution, ResolvedAt, ResolvedBy, ResolveMinutes) = (ResolvedBy, null, null, null, null);
            ReopenCount++;
            kind = TicketEventKind.Reopened;
        }
        else if (Status == TicketStatus.Open && to.Status == TicketStatus.InProgress)
        {
            Answer(by, now, calendar);
            kind = TicketEventKind.Started;
        }
        else if (to.Status == TicketStatus.Closed)
        {
            kind = TicketEventKind.Closed;
        }

        Enter(to, now);
        Log(kind, by, now, from.Name, to.Name, DeskErrors.Opt(text) is { } note ? Short(note) : null);
        return Result.Success();
    }

    public Result<TicketComment> Comment(string? body, string by, DateTimeOffset now, WorkingCalendar calendar)
    {
        if (Status == TicketStatus.Closed)
        {
            return DeskErrors.Status(Number, Status);
        }

        if (!DeskErrors.Text(body, MaxText))
        {
            return DeskErrors.Invalid($"A comment has 1 to {MaxText} characters.");
        }

        var comment = new TicketComment(Id, body!.Trim(), by, now);
        _comments.Add(comment);
        if (by == AssignedTo && IsOpen)
        {
            Answer(by, now, calendar);
        }

        Log(TicketEventKind.Commented, by, now, note: Short(comment.Body));
        return comment;
    }

    /// <summary>A solved one stays: it counts in the figures of whoever solved it.</summary>
    public Result Delete(string by, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return DeskErrors.Status(Number, Status);
        }

        Log(TicketEventKind.Deleted, by, now);
        return Result.Success();
    }

    public Result<TicketFile> AddFile(Guid id, string? fileName, string? contentType, long size, Guid? commentId, string by, DateTimeOffset now)
    {
        if (Status == TicketStatus.Closed)
        {
            return DeskErrors.Status(Number, Status);
        }

        var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/')).Trim();
        if (name.Length is 0 or > 200 || name.Any(char.IsControl) || (commentId is { } comment && _comments.All(c => c.Id != comment || c.WrittenBy != by)))
        {
            return DeskErrors.Invalid("The file needs a name of up to 200 characters, and goes with the ticket or with your own comment.");
        }

        var file = new TicketFile(id, Id, commentId, name, contentType is { Length: > 0 and <= 100 } ? contentType : "application/octet-stream", size, by, now);
        _files.Add(file);
        Log(TicketEventKind.FileAdded, by, now, note: name);
        return file;
    }

    public Result RemoveFile(TicketFile file, string by, DateTimeOffset now)
    {
        if (Status == TicketStatus.Closed)
        {
            return DeskErrors.Status(Number, Status);
        }

        _files.Remove(file);
        Log(TicketEventKind.FileRemoved, by, now, note: file.FileName);
        return Result.Success();
    }

    /// <summary>What has become late since the last look; each is noted once.</summary>
    public void CheckDeadlines(string escalateTo, string by, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return;
        }

        if (AnsweredAt is null && AnswerLateAt is null && AnswerBy <= now)
        {
            AnswerLateAt = now;
            Log(TicketEventKind.AnswerLate, by, now);
        }

        if (EscalatedAt is null && DueAt <= now)
        {
            EscalatedAt = now;
            Log(TicketEventKind.Escalated, by, now, to: escalateTo);
        }
    }

    private void SetDeadlines(SeverityLevel level, WorkingCalendar calendar, DateTimeOffset now)
    {
        Severity = level.Severity;
        AnswerBy = calendar.Add(OpenedAt, TimeSpan.FromHours(level.AnswerHours));
        DueAt = calendar.Add(OpenedAt, TimeSpan.FromHours(level.ResolveHours));
        // More time than before: it can become late again.
        AnswerLateAt = AnswerBy > now ? null : AnswerLateAt;
        EscalatedAt = DueAt > now ? null : EscalatedAt;
    }

    private void Enter(TicketStage stage, DateTimeOffset now) => (StageId, Status, StageSince) = (stage.Id, stage.Status, now);

    private Result SetText(string? title, string? description)
    {
        if (!DeskErrors.Text(title, MaxTitle) || description?.Trim().Length > MaxText)
        {
            return DeskErrors.Invalid($"A ticket needs a title of up to {MaxTitle} characters; the description has up to {MaxText}.");
        }

        (Title, Description) = (title!.Trim(), DeskErrors.Opt(description));
        return Result.Success();
    }

    private void Answer(string by, DateTimeOffset now, WorkingCalendar calendar)
    {
        if (AnsweredAt is null)
        {
            (AnsweredAt, AnsweredBy, AnswerMinutes) = (now, by, Minutes(calendar, now));
        }
    }

    private int Minutes(WorkingCalendar calendar, DateTimeOffset now) => (int)calendar.Between(OpenedAt, now).TotalMinutes;

    private static string Short(string text) => text.Length > TicketEvent.MaxNote ? text[..(TicketEvent.MaxNote - 1)] + "…" : text;

    private void Log(TicketEventKind kind, string by, DateTimeOffset now, string? from = null, string? to = null, string? note = null)
    {
        Version++;
        _events.Add(new TicketEvent(Id, kind, by, now, from, to, note));
    }
}

/// <summary>One step in the life of a ticket. Never changed or deleted.</summary>
public sealed class TicketEvent : Entity
{
    public const int MaxNote = 500;

    private TicketEvent() { } // EF Core

    internal TicketEvent(Guid ticketId, TicketEventKind kind, string by, DateTimeOffset at, string? from, string? to, string? note) =>
        (TicketId, Kind, By, At, From, To, Note) = (ticketId, kind, by, at, from, to, note);

    public Guid TicketId { get; private set; }

    public TicketEventKind Kind { get; private set; }

    public string By { get; private set; } = string.Empty;

    public DateTimeOffset At { get; private set; }

    /// <summary>The person, the severity or the stage before.</summary>
    public string? From { get; private set; }

    public string? To { get; private set; }

    public string? Note { get; private set; }
}

public sealed class TicketComment : Entity
{
    private TicketComment() { } // EF Core

    internal TicketComment(Guid ticketId, string body, string by, DateTimeOffset at) => (TicketId, Body, WrittenBy, WrittenAt) = (ticketId, body, by, at);

    public Guid TicketId { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public string WrittenBy { get; private set; } = string.Empty;

    public DateTimeOffset WrittenAt { get; private set; }
}

/// <summary>A file on a ticket or on a comment. The bytes lie in the store under its id.</summary>
public sealed class TicketFile : Entity
{
    private TicketFile() { } // EF Core

    internal TicketFile(Guid id, Guid ticketId, Guid? commentId, string fileName, string contentType, long sizeBytes, string by, DateTimeOffset at) =>
        (Id, TicketId, CommentId, FileName, ContentType, SizeBytes, AddedBy, AddedAt) = (id, ticketId, commentId, fileName, contentType, sizeBytes, by, at);

    public Guid TicketId { get; private set; }

    public Guid? CommentId { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeBytes { get; private set; }

    public string AddedBy { get; private set; } = string.Empty;

    public DateTimeOffset AddedAt { get; private set; }
}
