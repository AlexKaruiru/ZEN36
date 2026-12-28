using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Desk.Domain;

/// <summary>When people work on one day of the week. No times: they do not.</summary>
public sealed class WorkingDay : AuditableEntity
{
    private WorkingDay() { } // EF Core

    public WorkingDay(DayOfWeek day, TimeOnly? from, TimeOnly? to)
    {
        Day = day;
        (FromTime, ToTime) = (from, to);
    }

    public DayOfWeek Day { get; private set; }

    public TimeOnly? FromTime { get; private set; }

    public TimeOnly? ToTime { get; private set; }

    public Result Set(TimeOnly? from, TimeOnly? to)
    {
        if (from is null != to is null || from >= to)
        {
            return DeskErrors.Invalid($"{Day}: give both times, the end after the start, or neither.");
        }

        (FromTime, ToTime) = (from, to);
        return Result.Success();
    }
}

/// <summary>A public holiday or another day nobody works.</summary>
public sealed class ClosedDay : AuditableEntity
{
    private ClosedDay() { } // EF Core

    private ClosedDay(DateOnly date, string name) => (Date, Name) = (date, name);

    public DateOnly Date { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public static Result<ClosedDay> Create(DateOnly date, string? name) =>
        DeskErrors.Text(name, 100) ? new ClosedDay(date, name!.Trim()) : DeskErrors.Invalid("Give the closed day a name of up to 100 characters.");
}

/// <summary>Counts only time in which people work.</summary>
public sealed class WorkingCalendar(IEnumerable<WorkingDay> days, IEnumerable<DateOnly> closed, TimeSpan utcOffset)
{
    /// <summary>Further ahead nobody plans: a calendar without working time must not count for ever.</summary>
    private const int MaxDays = 1500;

    private readonly Dictionary<DayOfWeek, (TimeOnly From, TimeOnly To)> _days =
        days.Where(d => d is { FromTime: not null, ToTime: not null }).ToDictionary(d => d.Day, d => (d.FromTime!.Value, d.ToTime!.Value));

    private readonly HashSet<DateOnly> _closed = [.. closed];

    public bool HasHours => _days.Count > 0;

    /// <summary>The moment at which so much working time has passed. Falls on the end of a day, not on the start of the next.</summary>
    public DateTimeOffset Add(DateTimeOffset start, TimeSpan work)
    {
        var left = work;
        foreach (var (from, to) in Spans(start))
        {
            if (left <= to - from)
            {
                return from + left;
            }

            left -= to - from;
        }

        return start + work;
    }

    public TimeSpan Between(DateTimeOffset start, DateTimeOffset end)
    {
        var sum = TimeSpan.Zero;
        foreach (var (from, to) in Spans(start))
        {
            if (from >= end)
            {
                break;
            }

            sum += (to < end ? to : end) - from;
        }

        return sum;
    }

    /// <summary>The first moment of a day there.</summary>
    public DateTimeOffset StartOf(DateOnly day) => At(day, TimeOnly.MinValue);

    private IEnumerable<(DateTimeOffset From, DateTimeOffset To)> Spans(DateTimeOffset start)
    {
        var first = DateOnly.FromDateTime(start.ToOffset(utcOffset).DateTime);
        for (var i = 0; i < MaxDays; i++)
        {
            var day = first.AddDays(i);
            if (_closed.Contains(day) || !_days.TryGetValue(day.DayOfWeek, out var hours))
            {
                continue;
            }

            var (from, to) = (At(day, hours.From), At(day, hours.To));
            if (to > start)
            {
                yield return (from > start ? from : start, to);
            }
        }
    }

    private DateTimeOffset At(DateOnly day, TimeOnly time) => new DateTimeOffset(day.ToDateTime(time), utcOffset).ToUniversalTime();
}
