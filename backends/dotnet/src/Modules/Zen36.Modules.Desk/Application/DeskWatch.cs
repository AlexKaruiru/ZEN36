using Microsoft.Extensions.Options;
using Zen36.Modules.Desk.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Desk.Application;

/// <summary>Background: what became late is noted and escalated; what was solved long ago is closed.</summary>
public sealed class DeskDeadlines(IDeskStore store, DeskSetupService setup, IOptionsMonitor<DeskOptions> options, IClock clock)
{
    public const string Actor = "system:desk";

    public async Task RunAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var days = options.CurrentValue.AutoCloseDays;
        var due = await store.DueAsync(now, days > 0 ? now.AddDays(-days) : null, ct);
        if (due.Count == 0)
        {
            return;
        }

        var people = (await store.ListAsync<TicketCategory>(null, ct)).ToDictionary(c => c.Id, c => c.EscalateTo);
        var stages = await setup.OrderedStagesAsync(ct);
        var calendar = await setup.CalendarAsync(ct);
        foreach (var t in due)
        {
            if (t.Status == TicketStatus.Resolved)
            {
                t.Move(stages.Single(s => s.Id == t.StageId), TicketService.First(stages, StageKind.Closed), null, Actor, now, calendar);
            }
            else
            {
                t.CheckDeadlines(people[t.CategoryId], Actor, now);
            }
        }

        await store.TrySaveChangesAsync(ct); // false: someone works on one of them just now; the next round takes them
    }
}

/// <summary>Who hears of which step. Nobody hears of what they did themselves.</summary>
public sealed class DeskNotices(IDeskStore store) : INoticeSource
{
    public async Task<IReadOnlyList<Notice>> SinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
    {
        var events = await store.EventsSinceAsync(since, cancellationToken);
        if (events.Count == 0)
        {
            return [];
        }

        var people = (await store.ListAsync<TicketCategory>(null, cancellationToken)).ToDictionary(c => c.Id, c => c.EscalateTo);
        return
        [
            .. from x in events
               let e = x.Event
               let t = x.Ticket
               from told in Of(e, t, people[t.CategoryId])
               where told.User is not null && !string.Equals(told.User, e.By, StringComparison.OrdinalIgnoreCase)
               select new Notice(told.Kind, $"desk:{e.Id}", told.User.ToLowerInvariant(), TicketService.Use, t.Number, t.Title, $"/desk/tickets/{t.Id}",
                   e.By == DeskDeadlines.Actor ? null : e.By, e.Note),
        ];
    }

    private static IEnumerable<(string Kind, string? User)> Of(TicketEvent e, Ticket t, string behind) => e.Kind switch
    {
        TicketEventKind.Created => [e.To is null ? ("ticket.unassigned", behind) : ("ticket.assigned", e.To)],
        TicketEventKind.Assigned => [("ticket.assigned", e.To)],
        TicketEventKind.Commented => Distinct("ticket.comment", t.CreatedBy, t.AssignedTo),
        TicketEventKind.AnswerLate => [("ticket.answer_late", t.AssignedTo ?? behind)],
        TicketEventKind.Escalated => Distinct("ticket.escalated", behind, t.AssignedTo),
        TicketEventKind.Resolved => [("ticket.resolved", t.CreatedBy)],
        TicketEventKind.Reopened => [("ticket.reopened", t.AssignedTo)],
        _ => [],
    };

    private static IEnumerable<(string Kind, string? User)> Distinct(string kind, params string?[] users) =>
        users.Distinct(StringComparer.OrdinalIgnoreCase).Select(u => (kind, u));
}

/// <summary>How people do with their tickets, for performance reviews. Also in the report list.</summary>
public sealed class DeskPerformanceService(IDeskStore store, DeskSetupService setup, IUserDirectory users, IClock clock) : IReportSource
{
    public const string Permission = "desk.performance.view";

    public IReadOnlyList<ReportDefinition> Reports { get; } =
    [
        new("desk.performance", "Staff ticket performance", "desk", Permission, "Per person: tickets solved between two days, on time or late, working hours to answer and to solve, and what is open now.",
            [new("from", "From", ReportParameterType.Date, Required: true), new("to", "To", ReportParameterType.Date, Required: true)],
            [Num("rank", "Rank"), new("person", "User"), new("name", "Name"), Num("solved", "Solved"), Num("onTime", "On time"), Num("late", "Late"), Num("onTimePercent", "On time %"),
                Num("answerHours", "Hours to answer"), Num("solveHours", "Hours to solve"), Num("reopened", "Reopened"), Num("openNow", "Open now"), Num("lateNow", "Late now")]),
    ];

    private static ReportColumn Num(string key, string label) => new(key, label, ReportColumnType.Number);

    public async Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
    {
        var result = await RankAsync(args.Date("from")!.Value, args.Date("to")!.Value, cancellationToken);
        return result.IsFailure
            ? result.Error
            : new ReportDataset([.. result.Value.Select(p => (IReadOnlyList<object?>)
                [p.Rank, p.Person, p.Name, p.Solved, p.OnTime, p.Late, p.OnTimePercent, p.AnswerHours, p.SolveHours, p.Reopened, p.OpenNow, p.LateNow])]);
    }

    public async Task<Result<IReadOnlyList<StaffPerformanceDto>>> RankAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        // A day left out arrives as year 1; the ends of the calendar cannot be turned into a moment.
        if (from.Year < 1900 || to.Year > 9000 || to < from || to.DayNumber - from.DayNumber > 1100)
        {
            return DeskErrors.Invalid("Choose a first and a last day, at most three years apart.");
        }

        var calendar = await setup.CalendarAsync(ct);
        var (start, end) = (calendar.StartOf(from), calendar.StartOf(to.AddDays(1)));
        var solved = await store.ListAsync<Ticket>(t => t.ResolvedAt >= start && t.ResolvedAt < end, ct);
        var open = await store.ListAsync<Ticket>(t => t.AssignedTo != null && t.ResolvedAt == null, ct);
        var names = (await users.ListActiveAsync(ct)).ToDictionary(u => u.UserName, u => u.DisplayName, StringComparer.OrdinalIgnoreCase);
        var now = clock.UtcNow;
        static decimal? Hours(IEnumerable<int> minutes) => minutes.ToList() is { Count: > 0 } all ? decimal.Round((decimal)all.Average() / 60, 1, MidpointRounding.AwayFromZero) : null;

        var rows = solved.Select(t => t.ResolvedBy!).Concat(open.Select(t => t.AssignedTo!)).Distinct().Select(person =>
        {
            var mine = solved.Where(t => t.ResolvedBy == person).ToList();
            var has = open.Where(t => t.AssignedTo == person).ToList();
            var late = mine.Count(t => t.IsLate(now));
            return new StaffPerformanceDto(null, person, names.GetValueOrDefault(person, person), mine.Count, mine.Count - late, late,
                mine.Count == 0 ? null : decimal.Round(100m * (mine.Count - late) / mine.Count, 1, MidpointRounding.AwayFromZero),
                Hours(mine.Where(t => t.AnsweredBy == person && t.AnswerMinutes is not null).Select(t => t.AnswerMinutes!.Value)), Hours(mine.Select(t => t.ResolveMinutes ?? 0)),
                mine.Sum(t => t.ReopenCount), has.Count, has.Count(t => t.IsLate(now)));
        }).OrderByDescending(p => p.OnTimePercent ?? -1).ThenByDescending(p => p.Solved).ThenBy(p => p.Person, StringComparer.Ordinal).ToList();

        // Equal figures share a rank.
        for (var i = 0; i < rows.Count && rows[i].Solved > 0; i++)
        {
            var same = i > 0 && rows[i - 1].OnTimePercent == rows[i].OnTimePercent && rows[i - 1].Solved == rows[i].Solved;
            rows[i] = rows[i] with { Rank = same ? rows[i - 1].Rank : i + 1 };
        }

        return rows;
    }
}
