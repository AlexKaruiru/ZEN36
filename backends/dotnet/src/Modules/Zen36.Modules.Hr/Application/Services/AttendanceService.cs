using Microsoft.Extensions.Options;
using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>Who was there: per day, per month and for oneself. Worked out from the clock, leave and holidays each time, never stored.</summary>
public sealed class AttendanceService(
    IHrRepository store, IHrRecords records, IHrUnitOfWork unitOfWork, WorkWeekService week, ClockService clocking, LeaveService leave, IClock clock, ICurrentUser user, IOptions<HrOptions> options)
{
    public async Task<Result<AttendanceRegisterDto>> DayAsync(DateOnly day, CancellationToken ct)
    {
        if (day.Year is < 2000 or > 9000)
        {
            return HrErrors.Invalid("Choose a day.");
        }

        var facts = await FactsAsync(null, day, day, ct);
        var rows = (await store.ListEmployeesAsync(ct)).Where(e => e.HireDate <= day && (e.ExitDate is null || e.ExitDate >= day))
            .Select(e => new AttendanceRowDto(e.Code, e.Name, e.Department, facts.Of(e, day))).ToList();
        return new AttendanceRegisterDto(day, facts.Calendar.HolidayOn(day)?.Name, rows);
    }

    public async Task<Result<IReadOnlyList<AttendanceMonthRowDto>>> MonthAsync(DateOnly period, CancellationToken ct)
    {
        if (period.Day != 1 || period.Year is < 2000 or > 9000)
        {
            return HrErrors.Invalid("The month is given by its first day.");
        }

        var facts = await FactsAsync(null, period, period.AddMonths(1).AddDays(-1), ct);
        return (await store.ListEmployeesAsync(ct)).Where(e => e.IsActiveIn(period)).Select(e =>
        {
            var days = Days(period).Select(d => facts.Of(e, d)).ToList();
            int Count(DayStatus status) => days.Count(d => d.Status == status);
            return new AttendanceMonthRowDto(
                e.Code, e.Name, e.Department, Count(DayStatus.Present) + Count(DayStatus.Late), Count(DayStatus.Late), Count(DayStatus.Absent), Count(DayStatus.Excused),
                days.Sum(d => d.LeaveDays), days.Sum(d => d.Hours), days);
        }).ToList();
    }

    /// <summary>For payroll: which working days of a month are not paid, as this client has set it.</summary>
    internal async Task<Func<Employee, PayDays>> PayDaysAsync(DateOnly period, CancellationToken ct)
    {
        var rules = options.Value;
        var facts = await FactsAsync(null, period, period.AddMonths(1).AddDays(-1), ct);
        var unpaid = (await records.ListAsync<LeaveType>(t => !t.IsPaid, ct)).Select(t => t.Id).ToHashSet();
        var working = Days(period).Where(d => facts.Calendar.HoursOn(d) is not null).ToList();
        return e =>
        {
            decimal notEmployed = 0, leaveDays = 0, absent = 0, suspended = 0;
            foreach (var day in working)
            {
                if (day < e.HireDate || day > e.ExitDate)
                {
                    notEmployed += rules.PayOnlyDaysEmployed ? 1 : 0;
                    continue;
                }

                var given = facts.Leave[e.Id].Where(l => l.IsGiven && l.FromDate <= day && l.ToDate >= day).ToList();
                var onUnpaidLeave = rules.DeductUnpaidLeave ? Math.Min(1, given.Where(l => unpaid.Contains(l.TypeId)).Sum(l => l.Portion)) : 0;
                leaveDays += onUnpaidLeave;
                if (facts.SuspendedOn(e.Id, day) is { } suspension)
                {
                    suspended += suspension.UnpaidPart * (1 - onUnpaidLeave); // never absent as well
                    continue;
                }

                absent += rules.DeductAbsence && facts.Of(e, day).Status == DayStatus.Absent ? 1 - Math.Min(1, given.Sum(l => l.Portion)) : 0;
            }

            return new(working.Count, notEmployed, leaveDays, absent, decimal.Round(suspended, 2, MidpointRounding.AwayFromZero));
        };
    }

    public async Task<Result<AttendanceOneDto>> OneAsync(string code, DateOnly day, CancellationToken ct) =>
        day.Year is < 2000 or > 9000 ? HrErrors.Invalid("Choose a day.")
        : await EmployeeAsync(code, ct) is { } employee ? await OneAsync(employee, day, ct)
        : HrErrors.EmployeeNotFound(code);

    /// <summary>The signed-in person's month, and whether they are in now.</summary>
    public async Task<Result<MyAttendanceDto>> MineAsync(DateOnly period, CancellationToken ct)
    {
        if (await leave.MeAsync(ct) is not { } me)
        {
            return HrErrors.NotLinked;
        }

        if (period.Day != 1 || period.Year is < 2000 or > 9000)
        {
            return HrErrors.Invalid("The month is given by its first day.");
        }

        var facts = await FactsAsync(me.Id, period, period.AddMonths(1).AddDays(-1), ct);
        var open = await clocking.OpenAsync(me.Id, clock.UtcNow, ct);
        return new MyAttendanceDto(me.Code, me.Name, open is not null, open?.At, clocking.OwnMethods(me), [.. Days(period).Select(d => facts.Of(me, d))]);
    }

    public async Task<Result<AttendanceOneDto>> MarkAsync(string code, DateOnly day, MarkDayRequest r, CancellationToken ct)
    {
        if (await EmployeeAsync(code, ct) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(code);
        }

        if (day > clocking.Local(clock.UtcNow) || day < employee.HireDate || day > employee.ExitDate)
        {
            return HrErrors.Invalid("Choose a day up to today on which this person worked here.");
        }

        if (await IsMeAsync(employee, ct))
        {
            return HrErrors.Invalid("Somebody else has to correct your own attendance.");
        }

        var note = (await records.ListAsync<AttendanceNote>(n => n.EmployeeId == employee.Id && n.Day == day, ct)).SingleOrDefault();
        if (r.Mark is not { } mark)
        {
            if (note is not null)
            {
                records.Remove(note);
            }
        }
        else
        {
            if (note is null)
            {
                records.Add(note = AttendanceNote.For(employee.Id, day));
            }

            if (note.Set(mark, r.Note) is { IsFailure: true } bad)
            {
                return bad.Error;
            }
        }

        return await unitOfWork.TrySaveChangesAsync(ct) ? await OneAsync(employee, day, ct) : HrErrors.Busy;
    }

    public async Task<Result<AttendanceOneDto>> AddAsync(string code, AddClockEventRequest r, CancellationToken ct)
    {
        if (await EmployeeAsync(code, ct) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(code);
        }

        var local = clocking.Local(r.At);
        if (r.Note?.Trim() is not { Length: > 0 and <= 300 } note || r.At > clock.UtcNow || local < employee.HireDate || local > employee.ExitDate)
        {
            return HrErrors.Invalid("Give a time that has passed, while this person worked here, and say why it is entered by hand (at most 300 characters).");
        }

        if (await IsMeAsync(employee, ct))
        {
            return HrErrors.Invalid("Somebody else has to correct your own attendance.");
        }

        var saved = await clocking.EnterAsync(employee, r.At, r.Direction, note, ct);
        return saved.IsFailure ? saved.Error : await OneAsync(employee, saved.Value.Day, ct);
    }

    public async Task<Result<AttendanceOneDto>> VoidAsync(Guid eventId, string? reason, CancellationToken ct)
    {
        if ((await records.ListAsync<ClockEvent>(e => e.Id == eventId, ct)).SingleOrDefault() is not { } clocked)
        {
            return HrErrors.NotFound("The clocking");
        }

        var employee = (await records.ListAsync<Employee>(e => e.Id == clocked.EmployeeId, ct)).Single();
        if (await IsMeAsync(employee, ct))
        {
            return HrErrors.Invalid("Somebody else has to correct your own attendance.");
        }

        if (clocked.Void(user.UserName ?? string.Empty, reason, clock.UtcNow) is { IsFailure: true } bad)
        {
            return bad.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await OneAsync(employee, clocked.Day, ct);
    }

    private async Task<bool> IsMeAsync(Employee employee, CancellationToken ct) => (await leave.MeAsync(ct))?.Id == employee.Id;

    private Task<Employee?> EmployeeAsync(string? code, CancellationToken ct) => store.GetEmployeeAsync((code ?? string.Empty).Trim().ToUpperInvariant(), false, ct);

    private static IEnumerable<DateOnly> Days(DateOnly period) => Enumerable.Range(0, DateTime.DaysInMonth(period.Year, period.Month)).Select(period.AddDays);

    private async Task<AttendanceOneDto> OneAsync(Employee employee, DateOnly day, CancellationToken ct)
    {
        var facts = await FactsAsync(employee.Id, day, day, ct);
        var places = (await records.ListAsync<WorkPlace>(null, ct)).ToDictionary(p => p.Id, p => p.Name);
        var devices = (await records.ListAsync<ClockDevice>(null, ct)).ToDictionary(d => d.Id, d => d.Name);
        return new(employee.Code, employee.Name, facts.Of(employee, day), [.. facts.Events[employee.Id].OrderBy(e => e.At).Select(e => new ClockEventDto(
            e.Id, e.At, e.Direction, e.Method, e.PlaceId is { } p ? places.GetValueOrDefault(p) : null, e.DeviceId is { } d ? devices.GetValueOrDefault(d) : null,
            e.Latitude, e.Longitude, e.AccuracyMeters, e.DistanceMeters, e.Note, e.CreatedBy, e.VoidedAt, e.VoidedBy, e.VoidReason))]);
    }

    private async Task<Facts> FactsAsync(Guid? employeeId, DateOnly from, DateOnly to, CancellationToken ct) => new(
        await week.CalendarAsync(ct),
        (await records.ListAsync<ClockEvent>(e => e.Day >= from && e.Day <= to && (employeeId == null || e.EmployeeId == employeeId), ct)).ToLookup(e => e.EmployeeId),
        (await records.ListAsync<LeaveRequest>(l => l.FromDate <= to && l.ToDate >= from && (employeeId == null || l.EmployeeId == employeeId), ct)).ToLookup(l => l.EmployeeId),
        (await records.ListAsync<AttendanceNote>(n => n.Day >= from && n.Day <= to && (employeeId == null || n.EmployeeId == employeeId), ct)).ToDictionary(n => (n.EmployeeId, n.Day)),
        (await records.ListAsync<Suspension>(s => s.CancelledAt == null && s.FromDate <= to && (s.EndedOn == null || s.EndedOn >= from) && (employeeId == null || s.EmployeeId == employeeId), ct)).ToLookup(s => s.EmployeeId),
        await records.FirstDayKeptAsync(ct), clock.UtcNow, options.Value);

    private sealed record Facts(
        WorkCalendar Calendar, ILookup<Guid, ClockEvent> Events, ILookup<Guid, LeaveRequest> Leave, Dictionary<(Guid, DateOnly), AttendanceNote> Notes,
        ILookup<Guid, Suspension> Suspensions, DateOnly? KeptFrom,
        DateTimeOffset Now, HrOptions Options)
    {
        public Suspension? SuspendedOn(Guid employeeId, DateOnly day) => Suspensions[employeeId].FirstOrDefault(s => s.Covers(day));

        public AttendanceDayDto Of(Employee e, DateOnly day)
        {
            var note = Notes.GetValueOrDefault((e.Id, day));
            var d = DayResult.Of(e, day, Calendar, Events[e.Id], Leave[e.Id], note, KeptFrom, Now, Options.UtcOffset, Options.LateAfterMinutes, SuspendedOn(e.Id, day) is not null);
            var methods = Events[e.Id].Where(x => x.Day == day && x.VoidedAt is null).Select(x => x.Method).Distinct().Order().ToList();
            return new(day, d.Status, d.FirstIn, d.LastOut, d.Hours, d.LeaveDays, d.MissingOut, methods, note?.Mark, note?.Note);
        }
    }
}
