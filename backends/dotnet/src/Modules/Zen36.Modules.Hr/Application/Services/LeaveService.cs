using Zen36.Modules.Hr.Application.Dtos;
using Zen36.Modules.Hr.Application.Interfaces;
using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Services;

/// <summary>The working week and the public holidays: leave and attendance both count with them.</summary>
public sealed class WorkWeekService(IHrRecords records, IHrUnitOfWork unitOfWork)
{
    public async Task<WorkCalendar> CalendarAsync(CancellationToken ct) =>
        new(await records.ListAsync<WorkDay>(null, ct), await records.ListAsync<Holiday>(null, ct));

    public async Task<WorkWeekDto> GetAsync(CancellationToken ct) => new(
        [.. (await records.ListAsync<WorkDay>(null, ct)).OrderBy(d => ((int)d.Day + 6) % 7).Select(d => new WorkDayDto(d.Day, d.FromTime, d.ToTime))], // Monday first
        [.. (await records.ListAsync<Holiday>(null, ct)).OrderBy(h => h.Date).Select(h => h.ToDto())]);

    /// <summary>The whole week and all holidays, as they shall be. Leave already entered keeps its number of days.</summary>
    public async Task<Result<WorkWeekDto>> SetAsync(WorkWeekDto r, CancellationToken ct)
    {
        if (r.Days is not { Count: 7 } || r.Days.Select(d => d.Day).Distinct().Count() != 7 || r.Days.All(d => d.From is null))
        {
            return HrErrors.Invalid("Give each day of the week once, with working hours on at least one.");
        }

        if (r.Holidays is null || r.Holidays.Count > 500 || r.Holidays.Select(h => h.Date).Distinct().Count() != r.Holidays.Count)
        {
            return HrErrors.Invalid("A holiday is in the list twice, or there are more than 500.");
        }

        var days = (await records.ListAsync<WorkDay>(null, ct)).ToDictionary(d => d.Day);
        foreach (var d in r.Days)
        {
            if (days[d.Day].Set(d.From, d.To) is { IsFailure: true } bad)
            {
                return bad.Error;
            }
        }

        var kept = new HashSet<DateOnly>();
        foreach (var old in await records.ListAsync<Holiday>(null, ct))
        {
            if (r.Holidays.Any(h => h.Date == old.Date && h.EveryYear == old.EveryYear && h.Name?.Trim() == old.Name))
            {
                kept.Add(old.Date);
            }
            else
            {
                records.Remove(old);
            }
        }

        foreach (var h in r.Holidays.Where(h => !kept.Contains(h.Date)))
        {
            var made = Holiday.Create(h.Date, h.Name, h.EveryYear);
            if (made.IsFailure)
            {
                return made.Error;
            }

            records.Add(made.Value);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }
}

/// <summary>Leave: types, asking, approval, cancelling and balances per calendar year.</summary>
// Not yet: approval by the line manager, a leave year other than the calendar year, unpaid leave taken off the salary.
public sealed class LeaveService(
    IHrRepository store, IHrRecords records, IHrUnitOfWork unitOfWork, WorkWeekService week, ICurrentUser user, IClock clock, IApprovalPolicy approvals)
{
    public const string View = "hr.leave.view";
    public const string Manage = "hr.leave.manage";

    public async Task<IReadOnlyList<LeaveTypeDto>> TypesAsync(CancellationToken ct) =>
        [.. (await records.ListAsync<LeaveType>(null, ct)).OrderBy(t => t.Name).Select(t => t.ToDto())];

    public async Task<Result<LeaveTypeDto>> CreateTypeAsync(CreateLeaveTypeRequest r, CancellationToken ct)
    {
        var made = LeaveType.Create(r.Code, r.Name, r.DaysPerYear, r.IsPaid, r.CountsAllDays, r.CarryOverDays);
        if (made.IsFailure)
        {
            return made.Error;
        }

        records.Add(made.Value);
        return await unitOfWork.TrySaveChangesAsync(ct) ? made.Value.ToDto() : HrErrors.Exists($"Leave type {made.Value.Code}");
    }

    public async Task<Result<LeaveTypeDto>> UpdateTypeAsync(string code, UpdateLeaveTypeRequest r, CancellationToken ct)
    {
        if (await TypeAsync(code, ct) is not { } type)
        {
            return HrErrors.NotFound($"Leave type {code}");
        }

        var set = type.Update(r.Name, r.DaysPerYear, r.IsPaid, r.CarryOverDays, r.IsActive);
        if (set.IsFailure)
        {
            return set.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return type.ToDto();
    }

    public async Task<Result<LeaveDaysDto>> CountAsync(string typeCode, DateOnly from, DateOnly to, decimal portion, CancellationToken ct)
    {
        if (await TypeAsync(typeCode, ct) is not { } type)
        {
            return HrErrors.NotFound($"Leave type {typeCode}");
        }

        var calendar = await week.CalendarAsync(ct);
        var days = LeaveRequest.CountDays(type, from, to, portion, calendar);
        if (days.IsFailure)
        {
            return days.Error;
        }

        var holidays = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays)
            .Select(d => (Day: d, Holiday: calendar.HolidayOn(d))).Where(d => d.Holiday is not null)
            .Select(d => new HolidayDto(d.Day, d.Holiday!.Name, d.Holiday.EveryYear)).ToList();
        return new LeaveDaysDto(days.Value, holidays);
    }

    /// <summary>Leave on any of these days, latest first.</summary>
    public async Task<Result<IReadOnlyList<LeaveRequestDto>>> ListAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (from.Year < 2000 || to.Year > 9000 || to < from || to.DayNumber - from.DayNumber > 400)
        {
            return HrErrors.Invalid("Choose a first and a last day, at most 400 days apart.");
        }

        return (await records.ListAsync<LeaveRequest>(r => r.FromDate <= to && r.ToDate >= from, ct))
            .OrderByDescending(r => r.FromDate).ThenByDescending(r => r.Number).Select(r => r.ToDto()).ToList();
    }

    public async Task<Result<LeaveRequestDto>> GetAsync(Guid id, CancellationToken ct)
    {
        var request = (await records.ListAsync<LeaveRequest>(r => r.Id == id, ct)).SingleOrDefault();
        if (request is null || (!user.HasPermission(View) && !await IsMineAsync(request, ct)))
        {
            return HrErrors.NotFound("The leave");
        }

        return request.ToDto();
    }

    public async Task<Result<LeaveYearDto>> MineAsync(int year, CancellationToken ct) =>
        await MeAsync(ct) is { } me ? await YearAsync(me, year, ct) : HrErrors.NotLinked;

    public async Task<Result<LeaveYearDto>> OfAsync(string employeeCode, int year, CancellationToken ct) =>
        await EmployeeAsync(employeeCode, ct) is { } employee ? await YearAsync(employee, year, ct) : HrErrors.EmployeeNotFound(employeeCode);

    public async Task<Result<LeaveRequestDto>> AskAsync(AskLeaveRequest r, CancellationToken ct) =>
        await MeAsync(ct) is { } me ? await EnterAsync(me, r, ct) : HrErrors.NotLinked;

    public async Task<Result<LeaveRequestDto>> EnterAsync(EnterLeaveRequest r, CancellationToken ct) =>
        await EmployeeAsync(r.EmployeeCode, ct) is { } employee
            ? await EnterAsync(employee, new(r.TypeCode, r.From, r.To, r.Portion, r.StartTime, r.Reason), ct)
            : HrErrors.EmployeeNotFound(r.EmployeeCode);

    public Task<Result<LeaveRequestDto>> DecideAsync(Guid id, bool approve, string? remarks, CancellationToken ct) =>
        WithLockedAsync(id, async (request, token) =>
        {
            if (request.CancelledAt is not null)
            {
                return HrErrors.LeaveOver(request.Number);
            }

            if (await IsMineAsync(request, token))
            {
                return HrErrors.OwnLeave; // also when HR entered it for them
            }

            return approve ? request.Approve(user, remarks, clock.UtcNow) : request.Reject(user, remarks, clock.UtcNow);
        }, ct);

    /// <summary>The employee until the leave starts; HR always.</summary>
    public Task<Result<LeaveRequestDto>> CancelAsync(Guid id, string? reason, CancellationToken ct) =>
        WithLockedAsync(id, async (request, token) =>
        {
            if (!user.HasPermission(Manage))
            {
                if (!await IsMineAsync(request, token))
                {
                    return HrErrors.NotFound("The leave");
                }

                if (request.IsGiven && request.FromDate <= clock.Today)
                {
                    return HrErrors.LeaveStarted;
                }
            }

            return request.Cancel(user.UserName ?? string.Empty, reason, clock.UtcNow);
        }, ct);

    /// <summary>Everybody who works here in that year, with what they have left of each type in use.</summary>
    public async Task<Result<IReadOnlyList<EmployeeLeaveDto>>> BalancesAsync(int year, CancellationToken ct)
    {
        if (year is < 2000 or > 9000)
        {
            return HrErrors.Invalid("Choose a year.");
        }

        var (types, adjustments, requests) = await YearRecordsAsync(year, ct);
        return (await StaffOfAsync(year, ct)).Select(e => new EmployeeLeaveDto(e.Code, e.Name, e.Department, Balances(e, year, types, adjustments, requests))).ToList();
    }

    public async Task<Result<LeaveYearDto>> AdjustAsync(AdjustLeaveRequest r, CancellationToken ct)
    {
        if (await EmployeeAsync(r.EmployeeCode, ct) is not { } employee)
        {
            return HrErrors.EmployeeNotFound(r.EmployeeCode);
        }

        if (await TypeAsync(r.TypeCode, ct) is not { } type)
        {
            return HrErrors.NotFound($"Leave type {r.TypeCode}");
        }

        var made = LeaveAdjustment.Create(employee, type, r.Year, r.Days, r.Reason);
        if (made.IsFailure)
        {
            return made.Error;
        }

        records.Add(made.Value);
        await unitOfWork.SaveChangesAsync(ct);
        return await YearAsync(employee, r.Year, ct);
    }

    /// <summary>What is left of <paramref name="year"/> goes to the year after, up to what the type allows. Again: worked out anew.</summary>
    public async Task<Result<CarryOverResultDto>> CarryOverAsync(int year, CancellationToken ct)
    {
        if (year < 2000 || year > clock.Today.Year)
        {
            return HrErrors.Invalid("Days are carried over from this year or an earlier one.");
        }

        var (types, adjustments, requests) = await YearRecordsAsync(year, ct);
        var next = year + 1;
        var old = (await records.ListAsync<LeaveAdjustment>(a => a.Year == next && a.IsCarryOver, ct)).ToDictionary(a => (a.EmployeeId, a.TypeId));
        var (people, sum) = (0, 0m);
        foreach (var employee in (await StaffOfAsync(year, ct)).Where(e => e.ExitDate is null || e.ExitDate.Value.Year > year))
        {
            var mine = 0m;
            foreach (var type in types.Where(t => t.IsActive && t.DaysPerYear is not null))
            {
                var left = LeaveBalance.Of(type, employee.HireDate, year, adjustments.Where(a => a.EmployeeId == employee.Id), requests.Where(r => r.EmployeeId == employee.Id)).Left ?? 0;
                var days = Math.Clamp(left, 0, type.CarryOverDays);
                if (old.TryGetValue((employee.Id, type.Id), out var before))
                {
                    before.SetCarryOver(days);
                }
                else if (days > 0)
                {
                    records.Add(LeaveAdjustment.CarryOver(employee.Id, type.Id, next, days));
                }

                mine += days;
            }

            (people, sum) = (people + (mine > 0 ? 1 : 0), sum + mine);
        }

        return await unitOfWork.TrySaveChangesAsync(ct) ? new CarryOverResultDto(people, sum) : HrErrors.Busy;
    }

    /// <summary>Who the signed-in user is in HR.</summary>
    internal async Task<Employee?> MeAsync(CancellationToken ct)
    {
        var name = user.UserName?.ToLowerInvariant();
        return name is null ? null : (await records.ListAsync<Employee>(e => e.UserName == name, ct)).SingleOrDefault();
    }

    private async Task<bool> IsMineAsync(LeaveRequest request, CancellationToken ct) => await MeAsync(ct) is { } me && me.Id == request.EmployeeId;

    private Task<Employee?> EmployeeAsync(string? code, CancellationToken ct) => store.GetEmployeeAsync((code ?? string.Empty).Trim().ToUpperInvariant(), false, ct);

    private async Task<LeaveType?> TypeAsync(string? code, CancellationToken ct)
    {
        var clean = (code ?? string.Empty).Trim().ToUpperInvariant();
        return (await records.ListAsync<LeaveType>(t => t.Code == clean, ct)).SingleOrDefault();
    }

    private async Task<IReadOnlyList<Employee>> StaffOfAsync(int year, CancellationToken ct) =>
        [.. (await store.ListEmployeesAsync(ct)).Where(e => e.HireDate.Year <= year && (e.ExitDate is null || e.ExitDate.Value.Year >= year))];

    private async Task<(List<LeaveType> Types, List<LeaveAdjustment> Adjustments, List<LeaveRequest> Requests)> YearRecordsAsync(int year, CancellationToken ct)
    {
        var (first, last) = (new DateOnly(year, 1, 1), new DateOnly(year, 12, 31));
        return (await records.ListAsync<LeaveType>(null, ct), await records.ListAsync<LeaveAdjustment>(a => a.Year == year, ct),
            await records.ListAsync<LeaveRequest>(r => r.FromDate >= first && r.FromDate <= last, ct));
    }

    private static List<LeaveBalanceDto> Balances(Employee e, int year, List<LeaveType> types, List<LeaveAdjustment> adjustments, List<LeaveRequest> requests)
    {
        var (own, asked) = (adjustments.Where(a => a.EmployeeId == e.Id).ToList(), requests.Where(r => r.EmployeeId == e.Id).ToList());
        // A type no longer in use stays in view where something was taken from it.
        return [.. types.OrderBy(t => t.Name).Select(t => LeaveBalance.Of(t, e.HireDate, year, own, asked)).Where(b => b.Type.IsActive || b.Taken + b.Waiting > 0).Select(b => b.ToDto())];
    }

    private async Task<Result<LeaveYearDto>> YearAsync(Employee employee, int year, CancellationToken ct)
    {
        if (year is < 2000 or > 9000)
        {
            return HrErrors.Invalid("Choose a year.");
        }

        var (types, adjustments, requests) = await YearRecordsAsync(year, ct);
        var names = types.ToDictionary(t => t.Id, t => t.Name);
        return new LeaveYearDto(
            employee.Code, employee.Name, year, Balances(employee, year, types, adjustments, requests),
            [.. adjustments.Where(a => a.EmployeeId == employee.Id && a.Days != 0).OrderBy(a => a.CreatedAt)
                .Select(a => new LeaveAdjustmentDto(names[a.TypeId], a.Days, a.IsCarryOver, a.Reason, a.LastChangedBy, a.ModifiedAt ?? a.CreatedAt))],
            [.. requests.Where(r => r.EmployeeId == employee.Id).OrderByDescending(r => r.FromDate).ThenByDescending(r => r.Number).Select(r => r.ToDto())]);
    }

    private Task<Result<LeaveRequestDto>> EnterAsync(Employee employee, AskLeaveRequest r, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<LeaveRequestDto>(async ct =>
        {
            // One at a time per employee: two requests at once could take the same days twice.
            await unitOfWork.LockAsync<Employee>([employee.Id], ct);
            if (await TypeAsync(r.TypeCode, ct) is not { IsActive: true } type)
            {
                return HrErrors.NotFound($"Leave type {r.TypeCode}");
            }

            // A refusal rolls the counter back, so no number is lost.
            var made = LeaveRequest.Create(
                $"LV-{await unitOfWork.NextNumberAsync("LV", ct):D6}", employee, type, r.From, r.To, r.Portion, r.StartTime, r.Reason, await week.CalendarAsync(ct));
            if (made.IsFailure)
            {
                return made.Error;
            }

            var (_, adjustments, requests) = await YearRecordsAsync(r.From.Year, ct);
            // Two parts of one day go together while they are not more than the day.
            var mine = requests.Where(q => q.EmployeeId == employee.Id && q.Counts).ToList();
            var clashing = mine.Where(q => q.FromDate <= r.To && q.ToDate >= r.From).ToList();
            if (clashing.Count > 0 && (r.Portion == 1 || clashing.Any(q => q.Portion == 1) || clashing.Sum(q => q.Portion) + r.Portion > 1))
            {
                return HrErrors.LeaveClash(clashing[0].Number, clashing[0].FromDate, clashing[0].ToDate);
            }

            var left = LeaveBalance.Of(type, employee.HireDate, r.From.Year, adjustments.Where(a => a.EmployeeId == employee.Id), mine).Left;
            if (left < made.Value.Days)
            {
                return HrErrors.LeaveNotEnough(type.Name, left.Value, made.Value.Days);
            }

            var request = made.Value;
            request.ApplyApprovalPolicy(approvals, LeaveRequest.RecordType, user, clock.UtcNow);
            records.Add(request);
            await unitOfWork.SaveChangesAsync(ct);
            return request.ToDto();
        }, cancellationToken);

    private Task<Result<LeaveRequestDto>> WithLockedAsync(Guid id, Func<LeaveRequest, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<LeaveRequestDto>(async ct =>
        {
            await unitOfWork.LockAsync<LeaveRequest>([id], ct);
            if ((await records.ListAsync<LeaveRequest>(r => r.Id == id, ct)).SingleOrDefault() is not { } request)
            {
                return HrErrors.NotFound("The leave");
            }

            var done = await work(request, ct);
            if (done.IsFailure)
            {
                return done.Error;
            }

            await unitOfWork.SaveChangesAsync(ct);
            return request.ToDto();
        }, cancellationToken);
}
