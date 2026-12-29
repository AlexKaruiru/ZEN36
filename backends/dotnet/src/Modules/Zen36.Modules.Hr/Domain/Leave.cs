using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

/// <summary>Annual, sick, maternity: what the client's rules and the law of the country give.</summary>
public sealed class LeaveType : AuditableEntity
{
    private LeaveType() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>For a full year; null: no limit is kept (e.g. unpaid leave).</summary>
    public decimal? DaysPerYear { get; private set; }

    /// <summary>Unpaid leave is only marked as such: payroll does not take it off by itself yet.</summary>
    public bool IsPaid { get; private set; }

    /// <summary>Rest days and holidays inside the leave count too (maternity leave in many countries).</summary>
    public bool CountsAllDays { get; private set; }

    /// <summary>At most so many unused days go on to the next year; 0: they are lost.</summary>
    public decimal CarryOverDays { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Result<LeaveType> Create(string? code, string? name, decimal? daysPerYear, bool isPaid, bool countsAllDays, decimal carryOverDays)
    {
        var clean = code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!PayItem.CodePattern().IsMatch(clean))
        {
            return HrErrors.CodeInvalid;
        }

        var type = new LeaveType { Code = clean, CountsAllDays = countsAllDays };
        var set = type.Update(name, daysPerYear, isPaid, carryOverDays, true);
        return set.IsFailure ? set.Error : type;
    }

    /// <summary>How days are counted stays: leave already entered was counted that way.</summary>
    public Result Update(string? name, decimal? daysPerYear, bool isPaid, decimal carryOverDays, bool isActive)
    {
        if (name?.Trim() is not { Length: > 0 and <= 100 } cleanName)
        {
            return HrErrors.Invalid("Give the leave type a name of up to 100 characters.");
        }

        if (daysPerYear is <= 0 or > 366 || carryOverDays is < 0 or > 366 || !LeaveDays.IsQuarters(daysPerYear ?? 0) || !LeaveDays.IsQuarters(carryOverDays)
            || (daysPerYear is null && carryOverDays > 0))
        {
            return HrErrors.Invalid("Days are 0.25 to 366 a year in quarters of a day; only a type with a limit can carry days over.");
        }

        (Name, DaysPerYear, IsPaid, CarryOverDays, IsActive) = (cleanName, daysPerYear, isPaid, carryOverDays, isActive);
        return Result.Success();
    }
}

public static class LeaveDays
{
    public static bool IsQuarters(decimal days) => days * 4 == decimal.Truncate(days * 4);

    /// <summary>For a year in which somebody started later: by whole months, to the nearest quarter of a day.</summary>
    public static decimal Entitled(decimal daysPerYear, DateOnly hired, int year) =>
        hired.Year > year ? 0
        : hired.Year < year ? daysPerYear
        : Math.Round(daysPerYear * (13 - hired.Month) / 12 * 4, MidpointRounding.AwayFromZero) / 4;
}

/// <summary>
/// Leave somebody asked for (approval per policy "hr.leave_request"), whole days or a part of one day. It is entered once:
/// to change it, cancel it and ask again. The number of days is worked out when it is entered and stays.
/// </summary>
public sealed class LeaveRequest : ApprovableEntity
{
    public const string RecordType = "hr.leave_request";

    public const int MaxText = 500;

    private LeaveRequest() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid EmployeeId { get; private set; }

    public string EmployeeCode { get; private set; } = string.Empty;

    public string EmployeeName { get; private set; } = string.Empty;

    public Guid TypeId { get; private set; }

    public string TypeName { get; private set; } = string.Empty;

    public DateOnly FromDate { get; private set; }

    public DateOnly ToDate { get; private set; }

    /// <summary>1 for whole days; 0.25, 0.5 or 0.75 of one day.</summary>
    public decimal Portion { get; private set; }

    /// <summary>From what time, for a part of a day.</summary>
    public TimeOnly? StartTime { get; private set; }

    /// <summary>What it takes from the balance.</summary>
    public decimal Days { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancelledBy { get; private set; }

    public string? CancelReason { get; private set; }

    /// <summary>Asked for or given: it takes days and nothing else fits there.</summary>
    public bool Counts => CancelledAt is null && Status is (ApprovalStatus.Pending or ApprovalStatus.Approved);

    public bool IsGiven => CancelledAt is null && Status == ApprovalStatus.Approved;

    public static Result<decimal> CountDays(LeaveType type, DateOnly from, DateOnly to, decimal portion, WorkCalendar calendar)
    {
        if (from.Year < 2000 || from.Year > 9000 || to < from || from.Year != to.Year)
        {
            return HrErrors.Invalid("The last day cannot be before the first, and leave over New Year is entered per year.");
        }

        if (portion is not (0.25m or 0.5m or 0.75m or 1m) || (portion < 1 && from != to))
        {
            return HrErrors.Invalid("Leave is for whole days, or for a quarter, half or three quarters of one day.");
        }

        var days = (type.CountsAllDays ? to.DayNumber - from.DayNumber + 1 : calendar.WorkingDays(from, to)) * portion;
        return days > 0 ? days : HrErrors.LeaveNoWorkingDays;
    }

    public static Result<LeaveRequest> Create(
        string number, Employee employee, LeaveType type, DateOnly from, DateOnly to, decimal portion, TimeOnly? startTime, string? reason, WorkCalendar calendar)
    {
        var days = CountDays(type, from, to, portion, calendar);
        if (days.IsFailure)
        {
            return days.Error;
        }

        if (from < employee.HireDate || to > employee.ExitDate)
        {
            return HrErrors.LeaveNotEmployed(employee.Name);
        }

        if (reason?.Trim().Length > MaxText)
        {
            return HrErrors.Invalid($"The reason is at most {MaxText} characters.");
        }

        return new LeaveRequest
        {
            Number = number, EmployeeId = employee.Id, EmployeeCode = employee.Code, EmployeeName = employee.Name, TypeId = type.Id, TypeName = type.Name,
            FromDate = from, ToDate = to, Portion = portion, StartTime = portion < 1 ? startTime : null, Days = days.Value,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
        };
    }

    public Result Cancel(string by, string? reason, DateTimeOffset now)
    {
        if (!Counts)
        {
            return HrErrors.LeaveOver(Number);
        }

        if (reason?.Trim().Length > MaxText)
        {
            return HrErrors.Invalid($"The reason is at most {MaxText} characters.");
        }

        (CancelledAt, CancelledBy, CancelReason) = (now, by, string.IsNullOrWhiteSpace(reason) ? null : reason.Trim());
        return Result.Success();
    }
}

/// <summary>Days given or taken by hand (opening balance, a correction), or carried over from the year before.</summary>
public sealed class LeaveAdjustment : AuditableEntity
{
    private LeaveAdjustment() { } // EF Core

    public Guid EmployeeId { get; private set; }

    public Guid TypeId { get; private set; }

    public int Year { get; private set; }

    public decimal Days { get; private set; }

    /// <summary>One per employee, type and year; worked out again when the carry-over is repeated.</summary>
    public bool IsCarryOver { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public static Result<LeaveAdjustment> Create(Employee employee, LeaveType type, int year, decimal days, string? reason)
    {
        if (type.DaysPerYear is null)
        {
            return HrErrors.Invalid($"{type.Name} has no limit, so there is no balance to change.");
        }

        if (year is < 2000 or > 9000 || days == 0 || Math.Abs(days) > 366 || !LeaveDays.IsQuarters(days) || reason?.Trim() is not { Length: > 0 and <= LeaveRequest.MaxText } why)
        {
            return HrErrors.Invalid("Give the days in quarters of a day, more or fewer but not 0, and say why.");
        }

        return new LeaveAdjustment { EmployeeId = employee.Id, TypeId = type.Id, Year = year, Days = days, Reason = why };
    }

    public static LeaveAdjustment CarryOver(Guid employeeId, Guid typeId, int year, decimal days) =>
        new() { EmployeeId = employeeId, TypeId = typeId, Year = year, Days = days, IsCarryOver = true, Reason = $"Carried over from {year - 1}" };

    /// <summary>The carry-over again, after more leave was taken or given back.</summary>
    public void SetCarryOver(decimal days) => Days = days;
}

/// <param name="Left">After what is taken and what waits for approval; null: no limit.</param>
public sealed record LeaveBalance(LeaveType Type, decimal? Entitled, decimal Adjusted, decimal Taken, decimal Waiting, decimal? Left)
{
    public static LeaveBalance Of(LeaveType type, DateOnly hired, int year, IEnumerable<LeaveAdjustment> adjustments, IEnumerable<LeaveRequest> requests)
    {
        var mine = requests.Where(r => r.TypeId == type.Id && r.FromDate.Year == year).ToList();
        decimal? entitled = type.DaysPerYear is { } perYear ? LeaveDays.Entitled(perYear, hired, year) : null;
        var adjusted = adjustments.Where(a => a.TypeId == type.Id && a.Year == year).Sum(a => a.Days);
        var taken = mine.Where(r => r.IsGiven).Sum(r => r.Days);
        var waiting = mine.Where(r => r.Counts && !r.IsGiven).Sum(r => r.Days);
        return new(type, entitled, adjusted, taken, waiting, entitled + adjusted - taken - waiting);
    }
}
