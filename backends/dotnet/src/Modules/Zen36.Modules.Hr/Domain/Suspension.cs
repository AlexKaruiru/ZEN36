using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

public enum SuspensionOutcome
{
    /// <summary>Nothing was found against them.</summary>
    Cleared,
    Warned,
    Dismissed,
    Other,
}

public enum SuspensionState
{
    Coming,
    Running,
    Ended,
    Cancelled,
}

/// <summary>
/// Somebody may not work for a time, with all, a part or none of their pay. It lasts until it is ended, not until the day it was
/// expected to: payroll and the clock go by that.
/// </summary>
public sealed class Suspension : AuditableEntity
{
    public const int MaxText = 500;

    private Suspension() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid EmployeeId { get; private set; }

    public string EmployeeCode { get; private set; } = string.Empty;

    public string EmployeeName { get; private set; } = string.Empty;

    public DateOnly FromDate { get; private set; }

    public DateOnly? ExpectedUntil { get; private set; }

    /// <summary>What part of their pay they keep, 0 to 100.</summary>
    public int PayPercent { get; private set; }

    /// <summary>They cannot sign in while it lasts.</summary>
    public bool CloseSignIn { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    /// <summary>The last day of it.</summary>
    public DateOnly? EndedOn { get; private set; }

    public SuspensionOutcome? Outcome { get; private set; }

    public string? EndNote { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public string? EndedBy { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public string? CancelledBy { get; private set; }

    public string? CancelReason { get; private set; }

    private bool IsOpen => EndedOn is null && CancelledAt is null;

    public bool Covers(DateOnly day) => CancelledAt is null && FromDate <= day && (EndedOn is null || EndedOn >= day);

    /// <summary>What part of one of its days is not paid.</summary>
    public decimal UnpaidPart => (100 - PayPercent) / 100m;

    public SuspensionState State(DateOnly today) =>
        CancelledAt is not null ? SuspensionState.Cancelled
        : EndedOn < today ? SuspensionState.Ended
        : FromDate > today ? SuspensionState.Coming
        : SuspensionState.Running;

    /// <param name="others">All earlier ones of this person.</param>
    public static Result<Suspension> Create(
        string number, Employee employee, IEnumerable<Suspension> others, DateOnly fromDate, DateOnly? expectedUntil, int payPercent, bool closeSignIn, string? reason)
    {
        if (fromDate < employee.HireDate || fromDate > employee.ExitDate)
        {
            return HrErrors.LeaveNotEmployed(employee.Name);
        }

        if (others.FirstOrDefault(o => o.CancelledAt is null && (o.EndedOn is null || o.EndedOn >= fromDate)) is { } clash)
        {
            return HrErrors.SuspensionClash(clash.Number);
        }

        var made = new Suspension { Number = number, EmployeeId = employee.Id, EmployeeCode = employee.Code, EmployeeName = employee.Name, FromDate = fromDate, PayPercent = payPercent };
        var set = made.Change(expectedUntil, payPercent, closeSignIn, reason);
        return set.IsFailure ? set.Error : made;
    }

    public Result Change(DateOnly? expectedUntil, int payPercent, bool closeSignIn, string? reason)
    {
        if (!IsOpen)
        {
            return HrErrors.SuspensionClosed(Number);
        }

        if (expectedUntil < FromDate || payPercent is < 0 or > 100 || reason?.Trim() is not { Length: > 0 and <= MaxText } why)
        {
            return HrErrors.Invalid($"Say why (at most {MaxText} characters). The part that is paid is 0 to 100 percent, and it cannot be expected to end before it starts.");
        }

        (ExpectedUntil, PayPercent, CloseSignIn, Reason) = (expectedUntil, payPercent, closeSignIn, why);
        return Result.Success();
    }

    public Result End(DateOnly on, SuspensionOutcome outcome, string? note, string by, DateOnly today, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return HrErrors.SuspensionClosed(Number);
        }

        if (on < FromDate || on > today.AddMonths(1) || note?.Trim().Length > MaxText)
        {
            return HrErrors.Invalid($"The last day is not before the first and at most a month ahead; a note has at most {MaxText} characters.");
        }

        (EndedOn, Outcome, EndNote, EndedAt, EndedBy) = (on, outcome, string.IsNullOrWhiteSpace(note) ? null : note.Trim(), now, by);
        return Result.Success();
    }

    public Result Cancel(string? reason, string by, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return HrErrors.SuspensionClosed(Number);
        }

        if (reason?.Trim() is not { Length: > 0 and <= MaxText } why)
        {
            return HrErrors.Invalid($"Say why (at most {MaxText} characters).");
        }

        (CancelledAt, CancelledBy, CancelReason) = (now, by, why);
        return Result.Success();
    }
}
