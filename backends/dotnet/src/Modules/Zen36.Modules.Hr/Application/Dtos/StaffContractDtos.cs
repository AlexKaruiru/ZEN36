using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Application.Dtos;

/// <param name="LastDay">When it really ends: earlier if a later contract took over or the person leaves.</param>
/// <param name="StillHere">It ended and the person still works here.</param>
public sealed record StaffContractDto(
    Guid Id, string Number, string EmployeeCode, string EmployeeName, StaffContractKind Kind, DateOnly StartsOn, DateOnly? EndsOn, DateOnly? LastDay, DateOnly? ProbationEndsOn,
    DateOnly? ConfirmedOn, string? ConfirmedBy, string? Note, StaffContractState State, bool IsLatest, bool StillHere, string CreatedBy,
    DateTimeOffset? CancelledAt, string? CancelledBy, string? CancelReason, IReadOnlyList<ContractFileDto> Files);

/// <param name="Name">Of a template; null: a signed copy.</param>
public sealed record ContractFileDto(Guid Id, string? Name, string FileName, long SizeBytes, string AddedBy, DateTimeOffset AddedAt);

public sealed record StaffWithoutContractDto(string EmployeeCode, string EmployeeName, DateOnly HireDate);

public sealed record StaffContractsDto(IReadOnlyList<StaffContractDto> Contracts, IReadOnlyList<StaffWithoutContractDto> Without, int RemindDays, int MostProbationMonths);

public sealed record AddStaffContractRequest(string EmployeeCode, StaffContractKind Kind, DateOnly StartsOn, DateOnly? EndsOn, DateOnly? ProbationEndsOn, string? Note);

public sealed record ChangeStaffContractRequest(StaffContractKind Kind, DateOnly StartsOn, DateOnly? EndsOn, DateOnly? ProbationEndsOn, string? Note);

public sealed record ConfirmStaffContractRequest(DateOnly ConfirmedOn);

public sealed record CancelRecordRequest(string? Reason);

public sealed record SuspensionRowDto(
    Guid Id, string Number, string EmployeeCode, string EmployeeName, DateOnly FromDate, DateOnly? ExpectedUntil, DateOnly? EndedOn, int PayPercent, SuspensionState State,
    SuspensionOutcome? Outcome);

/// <param name="Days">Whole days not paid; 0: the payroll was made before the suspension was entered.</param>
public sealed record SuspensionMonthDto(DateOnly Period, string RunNumber, decimal Days, decimal Withheld, bool Counted);

public sealed record SuspensionDto(
    Guid Id, string Number, string EmployeeCode, string EmployeeName, DateOnly FromDate, DateOnly? ExpectedUntil, DateOnly? EndedOn, int PayPercent, bool CloseSignIn, string Reason,
    SuspensionState State, SuspensionOutcome? Outcome, string? EndNote, IReadOnlyList<SuspensionMonthDto> Months, string CreatedBy, DateTimeOffset? EndedAt, string? EndedBy,
    DateTimeOffset? CancelledAt, string? CancelledBy, string? CancelReason);

public sealed record SuspendRequest(string EmployeeCode, DateOnly FromDate, DateOnly? ExpectedUntil, int PayPercent, bool CloseSignIn, string? Reason);

public sealed record ChangeSuspensionRequest(DateOnly? ExpectedUntil, int PayPercent, bool CloseSignIn, string? Reason);

public sealed record EndSuspensionRequest(DateOnly EndedOn, SuspensionOutcome Outcome, string? Note);

public sealed record RehireRequest(string Code, DateOnly HireDate, string? Department, string? JobTitle, decimal BasicSalary);
