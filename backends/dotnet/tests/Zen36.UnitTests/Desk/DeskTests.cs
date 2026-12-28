using Xunit;
using Zen36.Modules.Desk.Domain;

namespace Zen36.UnitTests.Desk;

public sealed class DeskTests
{
    private static readonly TimeSpan Nairobi = TimeSpan.FromHours(3);

    /// <summary>Monday to Friday 08:00 to 17:00; Friday 1 January 2027 is a holiday.</summary>
    private static readonly WorkingCalendar Calendar = new(
        Enum.GetValues<DayOfWeek>().Select(d => d is DayOfWeek.Saturday or DayOfWeek.Sunday ? new WorkingDay(d, null, null) : new WorkingDay(d, new(8, 0), new(17, 0))),
        [new(2027, 1, 1)], Nairobi);

    private static readonly SeverityLevel High = new(Severity.High, "Work is at risk", 2, 9);
    private static readonly SeverityLevel Low = new(Severity.Low, "Can wait", 9, 45);

    private static readonly TicketStage[] Stages = [.. Enum.GetValues<StageKind>().Select((k, i) => new TicketStage(k.ToString(), k, i + 1))];

    private static TicketStage Stage(StageKind kind) => Stages.Single(s => s.Kind == kind);

    private static SharedKernel.Result Go(Ticket t, StageKind to, string? text, string by, DateTimeOffset at) =>
        t.Move(Stages.Single(s => s.Id == t.StageId), Stage(to), text, by, at, Calendar);

    private static DateTimeOffset At(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, Nairobi);

    private static Ticket New(DateTimeOffset now, string? to = "Bob") => Ticket.Create("ST-1", "Printer", null, Guid.NewGuid(), High, to, "ann", now, Calendar, Stage(to is null ? StageKind.New : StageKind.Assigned)).Value;

    private static IEnumerable<TicketEventKind> Kinds(Ticket t) => t.Events.Select(e => e.Kind);

    [Theory]
    [InlineData(28, 10, 0, 2, 28, 12)] // within a day
    [InlineData(28, 16, 0, 2, 29, 9)] // over night
    [InlineData(28, 20, 0, 2, 29, 10)] // made in the evening: counts from the morning
    [InlineData(28, 8, 0, 9, 28, 17)] // a whole day ends that evening
    [InlineData(26, 12, 0, 1, 28, 9)] // a Saturday
    public void Time_limits_count_working_hours(int day, int hour, int minute, int hours, int dueDay, int dueHour) =>
        Assert.Equal(At(dueDay, dueHour), Calendar.Add(At(day, hour, minute), TimeSpan.FromHours(hours)));

    [Fact]
    public void Closed_days_and_weekends_do_not_count()
    {
        var due = Calendar.Add(At(31, 16), TimeSpan.FromHours(2)); // Thursday; Friday is a holiday
        Assert.Equal(new DateTimeOffset(2027, 1, 4, 9, 0, 0, Nairobi), due);
        Assert.Equal(TimeSpan.FromHours(2), Calendar.Between(At(31, 16), due));
        Assert.Equal(TimeSpan.Zero, Calendar.Between(At(26, 9), At(27, 9)));
        Assert.False(new WorkingCalendar([], [], TimeSpan.Zero).HasHours);
    }

    [Fact]
    public void A_ticket_goes_from_one_to_another_until_it_is_solved()
    {
        var t = New(At(28, 10));
        Assert.Equal(("bob", At(28, 12), At(29, 10)), (t.AssignedTo, t.AnswerBy, t.DueAt));
        Assert.True(t.Assign("bob", null, "ann", At(28, 10), Stage(StageKind.Assigned)).IsFailure);
        Assert.True(t.Assign("cy", "knows printers", "bob", At(28, 11), Stage(StageKind.Assigned)).IsSuccess);
        Assert.True(Go(t, StageKind.InProgress, null, "cy", At(28, 11, 30)).IsSuccess);
        Assert.Equal((90, "cy"), (t.AnswerMinutes, t.AnsweredBy));
        Assert.True(Go(t, StageKind.Solved, " ", "cy", At(29, 9)).IsFailure);
        Assert.True(Go(t, StageKind.Solved, "New toner", "cy", At(29, 9)).IsSuccess);
        Assert.Equal((480, "cy", false), (t.ResolveMinutes, t.ResolvedBy, t.IsLate(At(31, 9))));
        Assert.True(Go(t, StageKind.Reopened, "Still pale", "ann", At(29, 12)).IsSuccess);
        Assert.True(t.IsLate(At(29, 12)));
        Assert.True(Go(t, StageKind.Solved, "New drum", "cy", At(29, 13)).IsSuccess);
        Assert.True(Go(t, StageKind.Closed, null, "ann", At(29, 14)).IsSuccess);
        Assert.True(t.Comment("Thanks", "ann", At(29, 15), Calendar).IsFailure);
        Assert.True(t.Delete("ann", At(29, 15)).IsFailure);
        Assert.Equal([TicketEventKind.Created, TicketEventKind.Assigned, TicketEventKind.Started, TicketEventKind.Resolved, TicketEventKind.Reopened, TicketEventKind.Resolved, TicketEventKind.Closed], Kinds(t));
    }

    [Fact]
    public void Testing_stops_the_clock_and_a_failed_test_goes_back_to_who_solved_it()
    {
        var t = New(At(28, 10));
        Assert.True(Go(t, StageKind.New, null, "bob", At(28, 11)).IsFailure); // someone has it
        Assert.True(Go(t, StageKind.Closed, null, "ann", At(28, 11)).IsFailure); // not solved
        Assert.True(Go(t, StageKind.Testing, null, "bob", At(28, 11)).IsFailure); // what was done?
        Assert.True(Go(t, StageKind.Testing, "New toner", "bob", At(28, 11)).IsSuccess);
        Assert.Equal((TicketStatus.Testing, "bob", At(28, 11)), (t.Status, t.ResolvedBy, t.StageSince));
        Assert.False(t.IsOpen || t.IsLate(At(31, 9)));
        Assert.True(t.Assign("cy", null, "bob", At(28, 12), Stage(StageKind.Assigned)).IsSuccess);
        Assert.Equal((TicketStatus.Testing, "cy"), (t.Status, t.AssignedTo));
        Assert.True(Go(t, StageKind.Reopened, null, "cy", At(28, 13)).IsFailure); // what is wrong?
        Assert.True(Go(t, StageKind.Reopened, "Still pale", "cy", At(28, 13)).IsSuccess);
        Assert.Equal((TicketStatus.InProgress, "bob", 1), (t.Status, t.AssignedTo, t.ReopenCount));
        Assert.True(Go(t, StageKind.Solved, "New drum", "bob", At(28, 14)).IsSuccess);
        Assert.True(Go(t, StageKind.Testing, null, "bob", At(28, 15)).IsSuccess);
        Assert.Equal((TicketEventKind.Moved, "Solved", "Testing"), (t.Events[^1].Kind, t.Events[^1].From, t.Events[^1].To));
        Assert.Equal((At(28, 14), "New drum"), (t.ResolvedAt!.Value, t.Resolution));
        Assert.True(t.Move(Stage(StageKind.Testing), new TicketStage("Old", StageKind.Closed, 9, isActive: false), null, "ann", At(28, 16), Calendar).IsFailure);
    }

    [Fact]
    public void Being_late_is_noted_once_and_more_time_starts_anew()
    {
        var t = New(At(28, 10));
        t.CheckDeadlines("boss", "system", At(28, 11));
        Assert.Single(t.Events);
        t.CheckDeadlines("boss", "system", At(28, 12));
        t.CheckDeadlines("boss", "system", At(28, 13));
        t.CheckDeadlines("boss", "system", At(29, 10));
        t.CheckDeadlines("boss", "system", At(29, 11));
        Assert.Equal([TicketEventKind.Created, TicketEventKind.AnswerLate, TicketEventKind.Escalated], Kinds(t));
        Assert.Equal("boss", t.Events[^1].To);
        Assert.True(t.Edit("Printer", null, t.CategoryId, Low, "ann", At(29, 11), Calendar).IsSuccess);
        Assert.Null(t.EscalatedAt);
        Assert.Equal(("High", "Low"), (t.Events[^1].From, t.Events[^1].To));
    }

    [Fact]
    public void Only_a_word_from_who_has_it_is_an_answer()
    {
        var t = New(At(28, 10));
        Assert.True(t.Comment("Hurry", "ann", At(28, 11), Calendar).IsSuccess);
        Assert.Null(t.AnsweredAt);
        var mine = t.Comment("On my way", "bob", At(28, 11), Calendar).Value;
        Assert.Equal(60, t.AnswerMinutes);
        Assert.True(t.AddFile(Guid.NewGuid(), "a.png", "image/png", 5, mine.Id, "ann", At(28, 11)).IsFailure); // someone else's comment
        Assert.Equal("a.png", t.AddFile(Guid.NewGuid(), "C:\\x\\a.png", "image/png", 5, mine.Id, "bob", At(28, 11)).Value.FileName);
    }

    [Fact]
    public void Settings_are_checked()
    {
        Assert.True(TicketCategory.Create("IT", "").IsFailure);
        Assert.True(High.Change("x", 5, 4).IsFailure);
        Assert.True(new WorkingDay(DayOfWeek.Monday, null, null).Set(new(9, 0), null).IsFailure);
        Assert.True(new WorkingDay(DayOfWeek.Monday, null, null).Set(new(9, 0), new(8, 0)).IsFailure);
    }
}
