using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

public enum StaffContractKind
{
    /// <summary>Open-ended; every other kind has a last day.</summary>
    Permanent,
    FixedTerm,
    Casual,
    Internship,
}

public enum StaffContractState
{
    Coming,
    Running,

    /// <summary>Its last day passed, or the person left.</summary>
    Ended,

    /// <summary>A later one took over.</summary>
    Replaced,
    Cancelled,
}

/// <summary>
/// On what terms somebody works here. A renewal or a change of terms is the next contract: it takes over from its first day, so the
/// older ones are the history. It does not touch pay: who works on after the end is still paid, and HR is reminded.
/// </summary>
public sealed class StaffContract : AuditableEntity
{
    public const int MaxText = 500;

    private StaffContract() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid EmployeeId { get; private set; }

    public string EmployeeCode { get; private set; } = string.Empty;

    public string EmployeeName { get; private set; } = string.Empty;

    public StaffContractKind Kind { get; private set; }

    public DateOnly StartsOn { get; private set; }

    /// <summary>As agreed.</summary>
    public DateOnly? EndsOn { get; private set; }

    public DateOnly? ProbationEndsOn { get; private set; }

    /// <summary>The probation is passed.</summary>
    public DateOnly? ConfirmedOn { get; private set; }

    public string? ConfirmedBy { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancelledBy { get; private set; }

    public string? CancelReason { get; private set; }

    public bool Counts => CancelledAt is null;

    /// <summary>On probation, and nobody said how it went.</summary>
    public bool WaitsForConfirmation => Counts && ProbationEndsOn is not null && ConfirmedOn is null;

    /// <param name="before">The one before that counts.</param>
    public static Result<StaffContract> Create(
        string number, Employee employee, StaffContract? before, StaffContractKind kind, DateOnly startsOn, DateOnly? endsOn, DateOnly? probationEndsOn, string? note, int mostProbationMonths)
    {
        var contract = new StaffContract { Number = number, EmployeeId = employee.Id, EmployeeCode = employee.Code, EmployeeName = employee.Name };
        var set = contract.Change(employee, before, kind, startsOn, endsOn, probationEndsOn, note, mostProbationMonths);
        return set.IsFailure ? set.Error : contract;
    }

    public Result Change(
        Employee employee, StaffContract? before, StaffContractKind kind, DateOnly startsOn, DateOnly? endsOn, DateOnly? probationEndsOn, string? note, int mostProbationMonths)
    {
        if (!Counts)
        {
            return HrErrors.ContractClosed(Number);
        }

        if (startsOn < employee.HireDate || startsOn > employee.ExitDate)
        {
            return HrErrors.Invalid($"{employee.Name} does not work here on the first day of this contract.");
        }

        if (startsOn <= before?.StartsOn)
        {
            return HrErrors.Invalid($"The next contract starts after {before.Number}, which started on {before.StartsOn:yyyy-MM-dd}.");
        }

        if (kind == StaffContractKind.Permanent ? endsOn is not null : endsOn is null || endsOn < startsOn || endsOn > startsOn.AddYears(10))
        {
            return HrErrors.Invalid("A permanent contract has no last day; every other kind has one, at most ten years after the first.");
        }

        if (probationEndsOn is { } probation && (probation < startsOn || probation >= startsOn.AddMonths(mostProbationMonths) || probation > endsOn))
        {
            return HrErrors.Invalid($"Probation ends within the contract, and at most {mostProbationMonths} months after its first day.");
        }

        if (note?.Trim().Length > MaxText)
        {
            return HrErrors.Invalid($"A note has at most {MaxText} characters.");
        }

        if (ConfirmedOn is not null && (probationEndsOn != ProbationEndsOn || startsOn > ConfirmedOn))
        {
            return HrErrors.ContractConfirmed(Number);
        }

        (Kind, StartsOn, EndsOn, ProbationEndsOn, Note) = (kind, startsOn, endsOn, probationEndsOn, string.IsNullOrWhiteSpace(note) ? null : note.Trim());
        return Result.Success();
    }

    public Result Confirm(DateOnly on, string by, DateOnly today)
    {
        if (!Counts)
        {
            return HrErrors.ContractClosed(Number);
        }

        if (!WaitsForConfirmation)
        {
            return HrErrors.ContractConfirmed(Number);
        }

        if (on < StartsOn || on > today)
        {
            return HrErrors.Invalid("Probation is passed on a day of this contract, today at the latest.");
        }

        (ConfirmedOn, ConfirmedBy) = (on, by);
        return Result.Success();
    }

    public Result Cancel(string? reason, string by, DateTimeOffset now)
    {
        if (!Counts)
        {
            return HrErrors.ContractClosed(Number);
        }

        if (reason?.Trim() is not { Length: > 0 and <= MaxText } why)
        {
            return HrErrors.Invalid($"Say why (at most {MaxText} characters).");
        }

        (CancelledAt, CancelledBy, CancelReason) = (now, by, why);
        return Result.Success();
    }

    /// <summary>The day it really ends: a later contract or the last day of work may come first. Null: open.</summary>
    /// <param name="next">The one after it that counts.</param>
    public DateOnly? LastDay(StaffContract? next, DateOnly? exitDate)
    {
        DateOnly? last = EndsOn;
        foreach (var other in new[] { next?.StartsOn.AddDays(-1), exitDate })
        {
            last = other < last || last is null ? other : last;
        }

        return last;
    }

    public StaffContractState State(StaffContract? next, DateOnly? exitDate, DateOnly today) =>
        !Counts ? StaffContractState.Cancelled
        : next?.StartsOn <= today ? StaffContractState.Replaced
        : LastDay(next, exitDate) < today ? StaffContractState.Ended
        : StartsOn > today ? StaffContractState.Coming
        : StaffContractState.Running;
}
