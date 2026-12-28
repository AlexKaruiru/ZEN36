using Microsoft.Extensions.Options;
using Zen36.Modules.Desk.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Desk.Application;

/// <summary>
/// Tickets between staff. Whoever made one, has or had it, or stands behind its category sees it; the others need
/// desk.tickets.manage_all. Who may do what is decided in <see cref="Rights"/>, the same for the buttons and the calls.
/// </summary>
// Not yet: waiting for someone else (the clock runs on), watching without being assigned, editing a comment.
public sealed class TicketService(IDeskStore store, DeskSetupService setup, ITicketFileStore files, ICurrentUser currentUser, IClock clock, IOptionsMonitor<DeskOptions> options)
{
    public const string Use = "desk.tickets.use";
    public const string ManageAll = "desk.tickets.manage_all";
    private const int MaxList = 1000;

    private string Me => (currentUser.UserName ?? string.Empty).ToLowerInvariant();

    private bool SeesAll => currentUser.HasPermission(ManageAll);

    public async Task<IReadOnlyList<StaffTicketSummaryDto>> ListAsync(bool withClosed, CancellationToken ct)
    {
        var names = (await store.ListAsync<TicketCategory>(null, ct)).ToDictionary(c => c.Id, c => c.Name);
        var stages = (await store.ListAsync<TicketStage>(null, ct)).ToDictionary(s => s.Id, s => s.Name);
        var now = clock.UtcNow;
        return [.. (await store.TicketsAsync(SeesAll ? null : Me, withClosed, MaxList, ct)).Select(t => new StaffTicketSummaryDto(
            t.Id, t.Number, t.Title, names.GetValueOrDefault(t.CategoryId, string.Empty), t.Severity, t.Status, stages[t.StageId], t.CreatedBy, t.AssignedTo, t.OpenedAt, t.AnswerBy, t.DueAt,
            t.AnsweredAt, t.ResolvedAt, t.IsLate(now), t.EscalatedAt is not null))];
    }

    public async Task<Result<StaffTicketDto>> GetAsync(Guid id, CancellationToken ct) =>
        await FindAsync(id, ct) is { } found ? Dto(found.Ticket, found.Category, await setup.OrderedStagesAsync(ct)) : NotFound;

    public async Task<Result<StaffTicketDto>> CreateAsync(StaffTicketRequest r, CancellationToken ct)
    {
        var category = (await store.ListAsync<TicketCategory>(c => c.Id == r.CategoryId && c.IsActive, ct)).FirstOrDefault();
        var level = (await store.ListAsync<SeverityLevel>(s => s.Severity == r.Severity, ct)).FirstOrDefault();
        if (category is null || level is null)
        {
            return DeskErrors.Invalid("Choose a category that is in use and a severity.");
        }

        if (!string.IsNullOrWhiteSpace(r.AssignedTo) && await setup.UnknownAsync(r.AssignedTo, ct) is { } unknown)
        {
            return unknown;
        }

        var calendar = await setup.CalendarAsync(ct);
        var stages = await setup.OrderedStagesAsync(ct);
        var made = Ticket.Create($"ST-{await store.NextNumberAsync(ct):D6}", r.Title, r.Description, category.Id, level, r.AssignedTo, Me, clock.UtcNow, calendar,
            First(stages, string.IsNullOrWhiteSpace(r.AssignedTo) ? StageKind.New : StageKind.Assigned));
        if (made.IsFailure)
        {
            return made.Error;
        }

        store.Add(made.Value);
        return await store.TrySaveChangesAsync(ct) ? Dto(made.Value, category, stages) : DeskErrors.Busy;
    }

    public Task<Result<StaffTicketDto>> EditAsync(Guid id, StaffTicketRequest r, CancellationToken ct) => DoAsync(id, can => can.Edit, async (t, now, calendar) =>
    {
        // A category that went out of use stays on the tickets that have it.
        var category = (await store.ListAsync<TicketCategory>(c => c.Id == r.CategoryId && (c.IsActive || c.Id == t.CategoryId), ct)).FirstOrDefault();
        var level = (await store.ListAsync<SeverityLevel>(s => s.Severity == r.Severity, ct)).FirstOrDefault();
        return category is null || level is null
            ? DeskErrors.Invalid("Choose a category that is in use and a severity.")
            : t.Edit(r.Title, r.Description, category.Id, level, Me, now, calendar);
    }, ct);

    public Task<Result<StaffTicketDto>> AssignAsync(Guid id, AssignStaffTicketRequest r, CancellationToken ct) => DoAsync(id, can => can.Assign, async (t, now, _) =>
        await setup.UnknownAsync(r.AssignedTo, ct) is { } unknown ? unknown : t.Assign(r.AssignedTo, r.Note, Me, now, First(await setup.OrderedStagesAsync(ct), StageKind.Assigned)), ct);

    public async Task<Result<StaffTicketDto>> MoveAsync(Guid id, MoveStaffTicketRequest r, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } found)
        {
            return NotFound;
        }

        var (t, stages) = (found.Ticket, await setup.OrderedStagesAsync(ct));
        if (stages.FirstOrDefault(s => s.Id == r.StageId) is not { } to)
        {
            return DeskErrors.NotFound("The stage");
        }

        if (t.CanGoTo(to.Kind) && !MayMove(t, found.Category, to.Kind))
        {
            return NotTheirs;
        }

        var done = t.Move(stages.Single(s => s.Id == t.StageId), to, r.Text, Me, clock.UtcNow, await setup.CalendarAsync(ct));
        if (done.IsFailure)
        {
            return done.Error;
        }

        return await store.TrySaveChangesAsync(ct) ? await GetAsync(id, ct) : DeskErrors.Busy;
    }

    /// <summary>Everyone who sees it may comment.</summary>
    public async Task<Result<StaffTicketCommentDto>> CommentAsync(Guid id, string text, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } found)
        {
            return NotFound;
        }

        var made = found.Ticket.Comment(text, Me, clock.UtcNow, await setup.CalendarAsync(ct));
        if (made.IsFailure)
        {
            return made.Error;
        }

        return await store.TrySaveChangesAsync(ct) ? Dto(made.Value) : DeskErrors.Busy;
    }

    /// <summary>It disappears from every list; what happened to it stays in the database.</summary>
    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } found)
        {
            return NotFound;
        }

        if (found.Ticket.EnsureCanDelete(currentUser) is { IsFailure: true } notMine)
        {
            return notMine;
        }

        if (found.Ticket.Delete(Me, clock.UtcNow) is { IsFailure: true } bad)
        {
            return bad;
        }

        if (!await store.TrySaveChangesAsync(ct))
        {
            return DeskErrors.Busy;
        }

        await store.RemoveTicketAsync(id, ct);
        return await store.TrySaveChangesAsync(ct) ? Result.Success() : DeskErrors.Busy;
    }

    public async Task<Result<StaffTicketFileDto>> AddFileAsync(Guid id, Guid? commentId, string? fileName, string? contentType, Stream content, CancellationToken ct)
    {
        var o = options.CurrentValue;
        if (!files.IsReady)
        {
            return DeskErrors.Invalid("Files cannot be kept yet: no folder is set (Desk:StoragePath).");
        }

        if (o.BlockedExtensions.Contains(Path.GetExtension(fileName ?? string.Empty).Trim(), StringComparer.OrdinalIgnoreCase))
        {
            return DeskErrors.Invalid("Programs and scripts are not accepted.");
        }

        if (await FindAsync(id, ct) is not { } found)
        {
            return NotFound;
        }

        var temp = Guid.CreateVersion7();
        var size = await files.SaveAsync(temp, content, o.MaxFileMegabytes * 1024L * 1024L, ct);
        if (size is null or 0)
        {
            files.Delete(temp);
            return DeskErrors.Invalid(size is null ? $"The file is larger than {o.MaxFileMegabytes} MB." : "The file is empty.");
        }

        var made = found.Ticket.AddFile(temp, fileName, contentType, size.Value, commentId, Me, clock.UtcNow);
        if (made.IsFailure || !await store.TrySaveChangesAsync(ct))
        {
            files.Delete(temp);
            return made.IsFailure ? made.Error : DeskErrors.Busy;
        }

        return Dto(made.Value, found.Ticket);
    }

    public async Task<Result<(Stream Content, TicketFile File)>> OpenFileAsync(Guid id, Guid fileId, CancellationToken ct) =>
        await FindAsync(id, ct) is { } found && found.Ticket.Files.FirstOrDefault(f => f.Id == fileId) is { } file && files.Open(file.Id) is { } content
            ? (content, file)
            : DeskErrors.NotFound("The file");

    /// <summary>Only whoever added it.</summary>
    public async Task<Result> RemoveFileAsync(Guid id, Guid fileId, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } found || found.Ticket.Files.FirstOrDefault(f => f.Id == fileId) is not { } file)
        {
            return DeskErrors.NotFound("The file");
        }

        if (file.AddedBy != Me)
        {
            return DeskErrors.NotAllowed("Only the person who added a file can remove it.");
        }

        if (found.Ticket.RemoveFile(file, Me, clock.UtcNow) is { IsFailure: true } bad)
        {
            return bad;
        }

        store.Remove(file);
        if (!await store.TrySaveChangesAsync(ct))
        {
            return DeskErrors.Busy;
        }

        files.Delete(file.Id);
        return Result.Success();
    }

    private static Error NotFound => DeskErrors.NotFound("The ticket");

    private static Error NotTheirs => DeskErrors.NotAllowed("This step is for other people on the ticket.");

    /// <summary>The first in use that means this. A client without a stage for assigned ones uses the one for new ones.</summary>
    internal static TicketStage First(IReadOnlyList<TicketStage> stages, StageKind kind) =>
        stages.FirstOrDefault(s => s.IsActive && s.Kind == kind) ?? stages.First(s => s.IsActive && s.Kind == StageKind.New);

    private static bool Same(string? a, string? b) => a is not null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private async Task<Result<StaffTicketDto>> DoAsync(Guid id, Func<StaffTicketRightsDto, bool> may, Func<Ticket, DateTimeOffset, WorkingCalendar, Task<Result>> step, CancellationToken ct)
    {
        if (await FindAsync(id, ct) is not { } found)
        {
            return NotFound;
        }

        if (!may(Rights(found.Ticket, found.Category)))
        {
            // Late, or not theirs: two different answers.
            return may(Rights(found.Ticket, found.Category, anyStatus: true))
                ? DeskErrors.Status(found.Ticket.Number, found.Ticket.Status)
                : NotTheirs;
        }

        var done = await step(found.Ticket, clock.UtcNow, await setup.CalendarAsync(ct));
        if (done.IsFailure)
        {
            return done.Error;
        }

        return await store.TrySaveChangesAsync(ct) ? await GetAsync(id, ct) : DeskErrors.Busy;
    }

    private async Task<(Ticket Ticket, TicketCategory Category)?> FindAsync(Guid id, CancellationToken ct)
    {
        if (await store.TicketAsync(id, ct) is not { } t)
        {
            return null;
        }

        var category = (await store.ListAsync<TicketCategory>(c => c.Id == t.CategoryId, ct)).Single();
        var involved = Same(t.CreatedBy, Me) || Same(t.AssignedTo, Me) || Same(category.EscalateTo, Me)
            || t.Events.Any(e => e.Kind is TicketEventKind.Created or TicketEventKind.Assigned && Same(e.To, Me));
        return SeesAll || involved ? (t, category) : null;
    }

    private StaffTicketRightsDto Rights(Ticket t, TicketCategory category, bool anyStatus = false)
    {
        var (maker, has, behind) = (Same(t.CreatedBy, Me), Same(t.AssignedTo, Me), Same(category.EscalateTo, Me));
        var open = anyStatus || t.IsOpen;
        return new(
            Edit: open && (maker || SeesAll),
            Assign: (open || t.Status == TicketStatus.Testing) && (maker || has || behind || SeesAll),
            Delete: open && t.EnsureCanDelete(currentUser).IsSuccess);
    }

    /// <summary>For a stage the ticket can come to at all.</summary>
    private bool MayMove(Ticket t, TicketCategory category, StageKind to)
    {
        var (maker, has, behind) = (Same(t.CreatedBy, Me), Same(t.AssignedTo, Me), Same(category.EscalateTo, Me));
        return SeesAll && t.Status != TicketStatus.Open || to switch
        {
            StageKind.New or StageKind.Assigned => maker || has || behind || SeesAll,
            StageKind.InProgress when t.Status == TicketStatus.Open => has, // starting is a promise: nobody makes it for someone else
            StageKind.InProgress or StageKind.Reopened when !t.IsOpen => maker || (has && t.Status == TicketStatus.Testing),
            StageKind.InProgress => has || behind,
            StageKind.Closed => maker,
            _ => has || behind || SeesAll || (maker && !t.IsOpen),
        };
    }

    private StaffTicketDto Dto(Ticket t, TicketCategory c, IReadOnlyList<TicketStage> stages) => new(
        t.Id, t.Number, t.Title, t.Description, c.Id, c.Name, c.EscalateTo, t.Severity, t.Status, stages.Single(s => s.Id == t.StageId).Name, t.CreatedBy, t.AssignedTo, t.OpenedAt, t.AnswerBy, t.DueAt, t.AnsweredAt,
        t.ResolvedAt, t.ResolvedBy, t.Resolution, t.IsLate(clock.UtcNow), t.EscalatedAt is not null,
        [.. t.Comments.OrderBy(x => x.WrittenAt).Select(Dto)], [.. t.Files.OrderBy(x => x.AddedAt).Select(f => Dto(f, t))],
        [.. t.Events.OrderBy(e => e.At).ThenBy(e => e.Id).Select(e => new StaffTicketEventDto(e.Id, e.Kind, e.By, e.At, e.From, e.To, e.Note))], Rights(t, c),
        [.. stages.Where(s => s.IsActive && s.Id != t.StageId && t.CanGoTo(s.Kind) && MayMove(t, c, s.Kind)).Select(s => new StaffTicketMoveDto(s.Id, s.Name, s.Kind))]);

    private static StaffTicketCommentDto Dto(TicketComment c) => new(c.Id, c.Body, c.WrittenBy, c.WrittenAt);

    private StaffTicketFileDto Dto(TicketFile f, Ticket t) => new(f.Id, f.CommentId, f.FileName, f.SizeBytes, f.AddedBy, f.AddedAt, t.Status != TicketStatus.Closed && f.AddedBy == Me);
}
