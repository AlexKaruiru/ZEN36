using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

/// <summary>When staff work on one day of the week. No times: they do not.</summary>
// Not yet: shifts and rosters (one week for everybody).
public sealed class WorkDay : AuditableEntity
{
    private WorkDay() { } // EF Core

    public WorkDay(DayOfWeek day, TimeOnly? from, TimeOnly? to) => (Day, FromTime, ToTime) = (day, from, to);

    public DayOfWeek Day { get; private set; }

    public TimeOnly? FromTime { get; private set; }

    public TimeOnly? ToTime { get; private set; }

    public Result Set(TimeOnly? from, TimeOnly? to)
    {
        if (from is null != to is null || from >= to)
        {
            return HrErrors.Invalid($"{Day}: give both times, the end after the start, or neither.");
        }

        (FromTime, ToTime) = (from, to);
        return Result.Success();
    }
}

/// <summary>A public holiday, or another day nobody has to work.</summary>
public sealed class Holiday : AuditableEntity
{
    private Holiday() { } // EF Core

    public DateOnly Date { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>On the same day every year, from <see cref="Date"/> on. Easter and the like are entered per year.</summary>
    public bool EveryYear { get; private set; }

    public static Result<Holiday> Create(DateOnly date, string? name, bool everyYear) =>
        name?.Trim() is { Length: > 0 and <= 100 } clean
            ? new Holiday { Date = date, Name = clean, EveryYear = everyYear }
            : HrErrors.Invalid("Give the holiday a name of up to 100 characters.");

    public bool IsOn(DateOnly day) => day == Date || (EveryYear && day > Date && day.Month == Date.Month && day.Day == Date.Day);
}

/// <summary>Which days are working days, and from when to when.</summary>
public sealed class WorkCalendar(IEnumerable<WorkDay> days, IReadOnlyCollection<Holiday> holidays)
{
    private readonly Dictionary<DayOfWeek, (TimeOnly From, TimeOnly To)> _days =
        days.Where(d => d is { FromTime: not null, ToTime: not null }).ToDictionary(d => d.Day, d => (d.FromTime!.Value, d.ToTime!.Value));

    public Holiday? HolidayOn(DateOnly day) => holidays.FirstOrDefault(h => h.IsOn(day));

    /// <summary>The hours of that day; null on rest days and holidays.</summary>
    public (TimeOnly From, TimeOnly To)? HoursOn(DateOnly day) => HolidayOn(day) is null && _days.TryGetValue(day.DayOfWeek, out var hours) ? hours : null;

    public int WorkingDays(DateOnly from, DateOnly to)
    {
        var count = 0;
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            count += HoursOn(day) is null ? 0 : 1;
        }

        return count;
    }
}
