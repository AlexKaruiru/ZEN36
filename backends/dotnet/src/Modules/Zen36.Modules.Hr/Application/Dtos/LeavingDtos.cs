using Zen36.Modules.Hr.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Application.Dtos;

public enum LeavingState
{
    /// <summary>Works until the last day.</summary>
    Serving,

    /// <summary>The last day has passed; something is still to be cleared.</summary>
    Clearing,
    Cleared,
    Withdrawn,
}

public sealed record ClearanceCheckDto(string Area, string Name);

/// <summary>What everybody has to clear, and whether pay waits unless HR says otherwise.</summary>
public sealed record LeavingSetupDto(bool HoldPay, IReadOnlyList<ClearanceCheckDto> Checks);

public sealed record SetClearanceChecksRequest(IReadOnlyList<ClearanceCheckDto> Checks);

public sealed record EnterNoticeRequest(string EmployeeCode, LeavingReason Reason, DateOnly NoticeOn, DateOnly LastDay, DateOnly? HoldFrom, string? Note);

public sealed record ChangeNoticeRequest(DateOnly LastDay, DateOnly? HoldFrom, string? Note);

public sealed record WithdrawNoticeRequest(string? Reason);

public sealed record DecideClearanceRequest(ClearanceState State, decimal? Amount, string? Note);

public sealed record FinalPayRequest(DateOnly PayDate);

public sealed record LeavingRowDto(
    Guid Id, string Number, string EmployeeCode, string EmployeeName, LeavingReason Reason, DateOnly NoticeOn, DateOnly LastDay, DateOnly? HoldFrom, LeavingState State, int Open);

public sealed record ClearanceItemDto(Guid Id, string Area, string Name, ClearanceState State, decimal Amount, string? Note, string? DecidedBy, DateTimeOffset? DecidedAt);

public sealed record FinalRunDto(Guid Id, string Number, DateOnly Period, ApprovalStatus Status, bool IsPosted, decimal Net);

/// <summary><c>ToPay</c>: months held and not paid yet. <c>Owed</c>: charges the final pay was too small for.</summary>
public sealed record LeavingDto(
    Guid Id, string Number, string EmployeeCode, string EmployeeName, LeavingReason Reason, DateOnly NoticeOn, DateOnly LastDay, DateOnly? HoldFrom, string? Note, LeavingState State,
    IReadOnlyList<ClearanceItemDto> Items, decimal ChargesTotal, decimal Recovered, decimal Owed, IReadOnlyList<DateOnly> ToPay, IReadOnlyList<FinalRunDto> FinalRuns, string CreatedBy,
    DateTimeOffset? ClearedAt, string? ClearedBy, DateTimeOffset? WithdrawnAt, string? WithdrawnBy, string? WithdrawReason);
