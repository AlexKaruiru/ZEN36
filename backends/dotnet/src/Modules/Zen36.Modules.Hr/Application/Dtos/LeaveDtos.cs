using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Dtos;

public sealed record WorkDayDto(DayOfWeek Day, TimeOnly? From, TimeOnly? To);

public sealed record HolidayDto(DateOnly Date, string Name, bool EveryYear);

/// <summary>The week and the holidays, as a whole.</summary>
public sealed record WorkWeekDto(IReadOnlyList<WorkDayDto> Days, IReadOnlyList<HolidayDto> Holidays);

public sealed record CreateLeaveTypeRequest(string Code, string Name, decimal? DaysPerYear, bool IsPaid, bool CountsAllDays, decimal CarryOverDays);

public sealed record UpdateLeaveTypeRequest(string Name, decimal? DaysPerYear, bool IsPaid, decimal CarryOverDays, bool IsActive);

public sealed record LeaveTypeDto(string Code, string Name, decimal? DaysPerYear, bool IsPaid, bool CountsAllDays, decimal CarryOverDays, bool IsActive);

/// <param name="Portion">1 for whole days; 0.25, 0.5 or 0.75 of one day (then from = to).</param>
public sealed record AskLeaveRequest(string TypeCode, DateOnly From, DateOnly To, decimal Portion = 1, TimeOnly? StartTime = null, string? Reason = null);

/// <summary>HR enters it for somebody.</summary>
public sealed record EnterLeaveRequest(string EmployeeCode, string TypeCode, DateOnly From, DateOnly To, decimal Portion = 1, TimeOnly? StartTime = null, string? Reason = null);

public sealed record CancelLeaveRequest(string? Reason);

public sealed record LeaveRequestDto(
    Guid Id, string Number, string EmployeeCode, string EmployeeName, string TypeName, DateOnly From, DateOnly To, decimal Portion, TimeOnly? StartTime, decimal Days,
    string? Reason, ApprovalStatus Status, string CreatedBy, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    DateTimeOffset? CancelledAt, string? CancelledBy, string? CancelReason);

/// <summary>How many days a leave would take, and the holidays in it.</summary>
public sealed record LeaveDaysDto(decimal Days, IReadOnlyList<HolidayDto> Holidays);

public sealed record LeaveBalanceDto(string TypeCode, string TypeName, bool CountsAllDays, decimal? Entitled, decimal Adjusted, decimal Taken, decimal Waiting, decimal? Left);

public sealed record EmployeeLeaveDto(string EmployeeCode, string EmployeeName, string? Department, IReadOnlyList<LeaveBalanceDto> Balances);

public sealed record LeaveAdjustmentDto(string TypeName, decimal Days, bool IsCarryOver, string Reason, string By, DateTimeOffset At);

/// <summary>Somebody's leave in one year.</summary>
public sealed record LeaveYearDto(
    string EmployeeCode, string EmployeeName, int Year, IReadOnlyList<LeaveBalanceDto> Balances, IReadOnlyList<LeaveAdjustmentDto> Adjustments, IReadOnlyList<LeaveRequestDto> Requests);

public sealed record AdjustLeaveRequest(string EmployeeCode, string TypeCode, int Year, decimal Days, string Reason);

public sealed record CarryOverResultDto(int Employees, decimal Days);

internal static class LeaveMappings
{
    public static HolidayDto ToDto(this Holiday h) => new(h.Date, h.Name, h.EveryYear);

    public static LeaveTypeDto ToDto(this LeaveType t) => new(t.Code, t.Name, t.DaysPerYear, t.IsPaid, t.CountsAllDays, t.CarryOverDays, t.IsActive);

    public static LeaveBalanceDto ToDto(this LeaveBalance b) => new(b.Type.Code, b.Type.Name, b.Type.CountsAllDays, b.Entitled, b.Adjusted, b.Taken, b.Waiting, b.Left);

    public static LeaveRequestDto ToDto(this LeaveRequest r) => new(
        r.Id, r.Number, r.EmployeeCode, r.EmployeeName, r.TypeName, r.FromDate, r.ToDate, r.Portion, r.StartTime, r.Days, r.Reason, r.Status, r.CreatedBy,
        r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CancelledAt, r.CancelledBy, r.CancelReason);
}
