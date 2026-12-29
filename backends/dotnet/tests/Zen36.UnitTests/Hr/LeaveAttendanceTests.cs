using Xunit;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;

namespace Zen36.UnitTests.Hr;

public sealed class LeaveAttendanceTests
{
    private static readonly TimeSpan Nairobi = TimeSpan.FromHours(3);

    private static readonly WorkCalendar Calendar = new(
        Enum.GetValues<DayOfWeek>().Select(d => d is DayOfWeek.Saturday or DayOfWeek.Sunday ? new WorkDay(d, null, null) : new WorkDay(d, new(8, 0), new(17, 0))),
        [Holiday.Create(new(2020, 12, 25), "Christmas Day", true).Value, Holiday.Create(new(2026, 4, 3), "Good Friday", false).Value]);

    private static readonly Employee Ann = Employee.Create("E1", "Ann", null, null, new(2025, 1, 6), null, 100).Value;

    private static LeaveType Type(decimal? days = 21, bool all = false) => LeaveType.Create("AL", "Annual", days, true, all, 0).Value;

    private sealed class Person(string name) : ICurrentUser
    {
        public string? UserName => name;

        public bool HasPermission(string permission) => true;
    }

    private static LeaveRequest Given(DateOnly from, DateOnly to, decimal portion = 1)
    {
        var leave = LeaveRequest.Create("LV-1", Ann, Type(), from, to, portion, null, null, Calendar).Value;
        Assert.True(leave.Approve(new Person("boss"), null, DateTimeOffset.UtcNow).IsSuccess);
        return leave;
    }

    [Theory]
    [InlineData("2026-12-21", "2026-12-28", 1, false, 5)] // Monday to Monday, without a weekend and Christmas
    [InlineData("2026-12-21", "2026-12-28", 1, true, 8)]
    [InlineData("2026-04-02", "2026-04-02", 0.25, false, 0.25)]
    [InlineData("2026-04-02", "2026-04-02", 0.5, false, 0.5)]
    public void Days_leave_out_weekends_and_holidays(string from, string to, double portion, bool all, double days) =>
        Assert.Equal((decimal)days, LeaveRequest.CountDays(Type(all: all), DateOnly.Parse(from), DateOnly.Parse(to), (decimal)portion, Calendar).Value);

    [Theory]
    [InlineData("2026-04-03", "2026-04-05", 1, "hr.leave_no_working_days")] // a holiday and a weekend
    [InlineData("2026-12-30", "2027-01-04", 1, "hr.invalid")] // over New Year
    [InlineData("2026-12-21", "2026-12-22", 0.5, "hr.invalid")] // half of two days
    [InlineData("2026-12-21", "2026-12-21", 0.3, "hr.invalid")]
    [InlineData("2026-12-22", "2026-12-21", 1, "hr.invalid")]
    public void Days_refused(string from, string to, double portion, string code) =>
        Assert.Equal(code, LeaveRequest.CountDays(Type(), DateOnly.Parse(from), DateOnly.Parse(to), (decimal)portion, Calendar).Error.Code);

    [Fact]
    public void Who_starts_during_the_year_gets_a_part_in_quarters()
    {
        Assert.Equal(21, LeaveDays.Entitled(21, new(2025, 6, 1), 2026));
        Assert.Equal(12.25m, LeaveDays.Entitled(21, new(2026, 6, 15), 2026)); // 7 of 12 months
        Assert.Equal(0, LeaveDays.Entitled(21, new(2027, 1, 1), 2026));
    }

    private static DateTimeOffset At(string time) => new(DateTime.Parse(time), Nairobi);

    private static ClockEvent Event(string time, ClockDirection direction, string day) => new(Ann.Id, DateOnly.Parse(day), At(time), direction, new(ClockMethod.Scan));

    private static DayResult Day(string day, ClockEvent[]? events = null, LeaveRequest[]? leave = null, AttendanceNote? note = null, string now = "2026-12-31 12:00", string? keptFrom = "2026-12-01") =>
        DayResult.Of(Ann, DateOnly.Parse(day), Calendar, events ?? [], leave ?? [], note, keptFrom is null ? null : DateOnly.Parse(keptFrom), At(now), Nairobi, 10);

    [Fact]
    public void A_day_is_worked_out_from_clock_leave_and_calendar()
    {
        ClockEvent[] onTime = [Event("2026-12-21 08:10", ClockDirection.In, "2026-12-21"), Event("2026-12-21 13:00", ClockDirection.Out, "2026-12-21"),
            Event("2026-12-21 14:00", ClockDirection.In, "2026-12-21"), Event("2026-12-21 17:00", ClockDirection.Out, "2026-12-21")];
        Assert.Equal((DayStatus.Present, 7.83m), (Day("2026-12-21", onTime).Status, Day("2026-12-21", onTime).Hours));

        ClockEvent[] late = [Event("2026-12-21 08:11", ClockDirection.In, "2026-12-21")];
        Assert.Equal((DayStatus.Late, true), (Day("2026-12-21", late).Status, Day("2026-12-21", late).MissingOut));
        Assert.False(Day("2026-12-21", late, now: "2026-12-21 15:00").MissingOut); // still at work
        Assert.Equal((DayStatus.Present, 0.5m), (Day("2026-12-21", late, [Given(new(2026, 12, 21), new(2026, 12, 21), 0.5m)]).Status, 0.5m)); // came after half a day of leave

        Assert.Equal(DayStatus.Absent, Day("2026-12-22").Status);
        Assert.Equal(DayStatus.Absent, Day("2026-12-22", keptFrom: "2026-12-22").Status);
        Assert.Equal(DayStatus.NotKept, Day("2026-12-22", keptFrom: "2026-12-23").Status); // before the client started
        Assert.Equal(DayStatus.NotKept, Day("2026-12-22", keptFrom: null).Status);
        Assert.Equal(DayStatus.Expected, Day("2026-12-31").Status);
        Assert.Equal(DayStatus.Holiday, Day("2026-12-25").Status);
        Assert.Equal(DayStatus.RestDay, Day("2026-12-26").Status);
        Assert.Equal(DayStatus.NotEmployed, Day("2025-01-03").Status);
        LeaveRequest[] week = [Given(new(2026, 12, 21), new(2026, 12, 28))];
        Assert.Equal((DayStatus.OnLeave, 1m), (Day("2026-12-22", leave: week).Status, Day("2026-12-22", leave: week).LeaveDays));
        Assert.Equal((DayStatus.Holiday, 0m), (Day("2026-12-25", leave: week).Status, Day("2026-12-25", leave: week).LeaveDays));

        var note = AttendanceNote.For(Ann.Id, new(2026, 12, 22));
        Assert.True(note.Set(AttendanceMark.Excused, " ").IsFailure);
        Assert.True(note.Set(AttendanceMark.Excused, "Course").IsSuccess);
        Assert.Equal(DayStatus.Excused, Day("2026-12-22", note: note).Status);

        // Out after midnight belongs to the day of the in.
        ClockEvent[] night = [Event("2026-12-21 20:00", ClockDirection.In, "2026-12-21"), Event("2026-12-22 04:30", ClockDirection.Out, "2026-12-21")];
        Assert.Equal(8.5m, Day("2026-12-21", night).Hours);
    }

    [Fact]
    public void The_code_on_the_screen_lives_for_a_minute_at_most()
    {
        var place = WorkPlace.Create("HQ", "Head office", null, null, 100, false).Value;
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000); // the start of a step
        var (code, until) = place.CodeAt(now);
        Assert.Equal(now.AddSeconds(30), until);
        Assert.True(place.Accepts(code.ToLowerInvariant(), now.AddSeconds(59)));
        Assert.False(place.Accepts(code, now.AddSeconds(60)));
        Assert.False(place.Accepts(code, now.AddSeconds(-1)));
        Assert.False(place.Accepts("", now));
        Assert.False(WorkPlace.Create("HQ", "Other secret", null, null, 100, false).Value.Accepts(code, now));
        Assert.True(WorkPlace.Create("HQ", "x", null, null, 100, true).IsFailure); // needs a location it does not have
    }

    [Fact]
    public void A_pin_closes_after_five_wrong_ones()
    {
        var (pin, now) = (ClockPin.For(Guid.NewGuid()), DateTimeOffset.UtcNow);
        Assert.True(pin.Set("1111").IsFailure);
        Assert.True(pin.Set("12a4").IsFailure);
        Assert.True(pin.Set("4821").IsSuccess);
        Assert.DoesNotContain("4821", pin.Hash);
        for (var i = 0; i < 4; i++)
        {
            Assert.False(pin.Check("0000", now));
        }

        Assert.True(pin.Check("4821", now)); // starts counting again
        for (var i = 0; i < 5; i++)
        {
            Assert.False(pin.IsClosed(now));
            Assert.False(pin.Check(null, now));
        }

        Assert.True(pin.IsClosed(now.AddMinutes(14)));
        Assert.False(pin.IsClosed(now.AddMinutes(16)));
    }

    [Fact]
    public void Distance_between_two_places()
    {
        var (nairobi, mombasa) = (new GeoPoint(-1.2864, 36.8172), new GeoPoint(-4.0435, 39.6682));
        Assert.InRange(nairobi.MetersTo(mombasa), 435_000, 445_000);
        Assert.Equal(0, nairobi.MetersTo(nairobi));
    }

    [Theory]
    [InlineData("+254 712 345-678", "+254712345678")]
    [InlineData("0712345678", null)]
    public void Phones_have_their_country(string typed, string? kept)
    {
        var e = Employee.Create("E2", "Ben", null, null, new(2025, 1, 6), null, 100).Value;
        Assert.Equal(kept is not null, e.SetSignIn("Ben", typed, "", false).IsSuccess);
        Assert.Equal((kept, kept is null ? null : "ben"), (e.Phone, e.UserName));
    }
}
