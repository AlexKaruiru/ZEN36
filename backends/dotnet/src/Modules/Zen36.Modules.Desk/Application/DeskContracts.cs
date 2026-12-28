using System.Linq.Expressions;
using Zen36.Modules.Desk.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Desk.Application;

public interface IDeskStore
{
    Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity;

    /// <summary>Without its events, comments and files; the newest first.</summary>
    /// <param name="involving">Only those this person made, has, had, or stands in for as the category's person; null: all.</param>
    Task<List<Ticket>> TicketsAsync(string? involving, bool withClosed, int take, CancellationToken cancellationToken);

    /// <summary>With everything, tracked.</summary>
    Task<Ticket?> TicketAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Tracked: something about them has become late, or they stand solved since before <paramref name="solvedBefore"/>.</summary>
    Task<List<Ticket>> DueAsync(DateTimeOffset now, DateTimeOffset? solvedBefore, CancellationToken cancellationToken);

    Task<List<(TicketEvent Event, Ticket Ticket)>> EventsSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);

    Task<long> NextNumberAsync(CancellationToken cancellationToken);

    void Add<T>(T entity)
        where T : Entity;

    void Remove<T>(T entity)
        where T : Entity;

    /// <summary>Hides it. Its events, comments and files stay as they are.</summary>
    Task RemoveTicketAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>False when the same thing exists already, or someone else changed it first (the change is dropped).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

public interface ITicketFileStore
{
    bool IsReady { get; }

    /// <summary>The size; null when it is larger than allowed (nothing is kept).</summary>
    Task<long?> SaveAsync(Guid id, Stream content, long maxBytes, CancellationToken cancellationToken);

    Stream? Open(Guid id);

    void Delete(Guid id);
}

public sealed record DeskPersonDto(string Code, string Name);

public sealed record DeskCategoryDto(Guid Id, string Name, string EscalateTo, bool IsActive);

public sealed record SeverityLevelDto(Severity Severity, string Meaning, int AnswerHours, int ResolveHours);

/// <summary>What the ticket forms offer.</summary>
public sealed record DeskChoicesDto(IReadOnlyList<DeskPersonDto> People, IReadOnlyList<DeskCategoryDto> Categories, IReadOnlyList<SeverityLevelDto> Severities, int MaxFileMegabytes);

public sealed record DeskCategoryRequest(string Name, string EscalateTo, bool IsActive = true);

public sealed record SeverityLevelRequest(string Meaning, int AnswerHours, int ResolveHours);

public sealed record WorkingDayDto(DayOfWeek Day, TimeOnly? From, TimeOnly? To);

public sealed record ClosedDayDto(DateOnly Date, string Name);

public sealed record WorkingHoursDto(string TimeZone, IReadOnlyList<WorkingDayDto> Days, IReadOnlyList<ClosedDayDto> ClosedDays);

public sealed record WorkingHoursRequest(IReadOnlyList<WorkingDayDto> Days, IReadOnlyList<ClosedDayDto> ClosedDays);

public sealed record StaffTicketRequest(string Title, string? Description, Guid CategoryId, Severity Severity, string? AssignedTo = null);

public sealed record AssignStaffTicketRequest(string AssignedTo, string? Note = null);

public sealed record StaffTicketTextRequest(string Text);

/// <param name="Text">What was done when this solves it, what is still wrong when it opens it again; otherwise a note, if any.</param>
public sealed record MoveStaffTicketRequest(Guid StageId, string? Text = null);

public sealed record TicketStageDto(Guid Id, string Name, StageKind Kind, bool IsActive);

/// <param name="Id">Null: a new one.</param>
/// <param name="Kind">Cannot change later.</param>
public sealed record TicketStageRequest(Guid? Id, string Name, StageKind Kind, bool IsActive = true);

public sealed record StaffTicketSummaryDto(
    Guid Id, string Number, string Title, string Category, Severity Severity, TicketStatus Status, string Stage, string CreatedBy, string? AssignedTo, DateTimeOffset OpenedAt, DateTimeOffset AnswerBy,
    DateTimeOffset DueAt, DateTimeOffset? AnsweredAt, DateTimeOffset? ResolvedAt, bool Late, bool Escalated);

public sealed record StaffTicketEventDto(Guid Id, TicketEventKind Kind, string By, DateTimeOffset At, string? From, string? To, string? Note);

public sealed record StaffTicketCommentDto(Guid Id, string Body, string WrittenBy, DateTimeOffset WrittenAt);

public sealed record StaffTicketFileDto(Guid Id, Guid? CommentId, string FileName, long SizeBytes, string AddedBy, DateTimeOffset AddedAt, bool CanRemove);

/// <summary>What the signed-in user may do with it now.</summary>
public sealed record StaffTicketRightsDto(bool Edit, bool Assign, bool Delete);

/// <summary>A stage the signed-in user can move it to now.</summary>
public sealed record StaffTicketMoveDto(Guid StageId, string Name, StageKind Kind);

public sealed record StaffTicketDto(
    Guid Id, string Number, string Title, string? Description, Guid CategoryId, string Category, string EscalateTo, Severity Severity, TicketStatus Status, string Stage, string CreatedBy, string? AssignedTo,
    DateTimeOffset OpenedAt, DateTimeOffset AnswerBy, DateTimeOffset DueAt, DateTimeOffset? AnsweredAt, DateTimeOffset? ResolvedAt, string? ResolvedBy, string? Resolution, bool Late, bool Escalated,
    IReadOnlyList<StaffTicketCommentDto> Comments, IReadOnlyList<StaffTicketFileDto> Files, IReadOnlyList<StaffTicketEventDto> Events, StaffTicketRightsDto Can, IReadOnlyList<StaffTicketMoveDto> Moves);

/// <summary>
/// One person's tickets solved in a time. Rank: the share on time, then how many; null without any. Hours are working hours on average.
/// </summary>
public sealed record StaffPerformanceDto(
    int? Rank, string Person, string Name, int Solved, int OnTime, int Late, decimal? OnTimePercent, decimal? AnswerHours, decimal? SolveHours, int Reopened, int OpenNow, int LateNow);
