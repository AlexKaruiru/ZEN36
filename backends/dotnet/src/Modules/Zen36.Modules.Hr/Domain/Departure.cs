using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Hr.Domain;

public enum LeavingReason
{
    Resigned,
    ContractEnded,
    Retired,
    Redundant,
    Dismissed,
    Other,
}

public enum ClearanceState
{
    Open,

    /// <summary>Given back, settled, or not needed.</summary>
    Done,

    /// <summary>Not given back: the amount comes off the final pay.</summary>
    Charged,
}

/// <summary>
/// Somebody leaves: the notice, what they have to give back or settle, and whether their pay waits for that. From
/// <see cref="HoldFrom"/> on the monthly payroll leaves them out; after clearance the months held are paid on their own.
/// </summary>
public sealed class Departure : AuditableEntity
{
    public const int MaxText = 500;

    private readonly List<ClearanceItem> _items = [];

    private Departure() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid EmployeeId { get; private set; }

    public string EmployeeCode { get; private set; } = string.Empty;

    public string EmployeeName { get; private set; } = string.Empty;

    public LeavingReason Reason { get; private set; }

    public DateOnly NoticeOn { get; private set; }

    public DateOnly LastDay { get; private set; }

    /// <summary>First day of the first month whose pay waits; null: paid with everybody until the last day.</summary>
    public DateOnly? HoldFrom { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset? ClearedAt { get; private set; }

    public string? ClearedBy { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public string? WithdrawnBy { get; private set; }

    public string? WithdrawReason { get; private set; }

    public IReadOnlyList<ClearanceItem> Items => _items;

    public decimal ChargesTotal => _items.Where(i => i.State == ClearanceState.Charged).Sum(i => i.Amount);

    public bool Holds(DateOnly period) => WithdrawnAt is null && HoldFrom <= period;

    public static Result<Departure> Create(
        string number, Employee employee, LeavingReason reason, DateOnly noticeOn, DateOnly lastDay, DateOnly? holdFrom, string? note, IEnumerable<(string Area, string Name)> checks)
    {
        var departure = new Departure
        {
            Number = number, EmployeeId = employee.Id, EmployeeCode = employee.Code, EmployeeName = employee.Name, Reason = reason, NoticeOn = noticeOn,
        };
        var set = departure.Change(employee, lastDay, holdFrom, note);
        if (set.IsFailure)
        {
            return set.Error;
        }

        foreach (var (area, name) in checks)
        {
            departure._items.Add(new ClearanceItem(departure.Id, departure._items.Count + 1, area, name));
        }

        return departure;
    }

    public Result Change(Employee employee, DateOnly lastDay, DateOnly? holdFrom, string? note)
    {
        if (ClearedAt is not null || WithdrawnAt is not null)
        {
            return HrErrors.LeavingClosed(Number);
        }

        if (NoticeOn < employee.HireDate || lastDay < NoticeOn || lastDay > NoticeOn.AddYears(2))
        {
            return HrErrors.Invalid("The notice cannot be before the first day of work, nor the last day before the notice or more than two years after it.");
        }

        if (holdFrom is { } hold && (hold.Day != 1 || hold > lastDay || hold < new DateOnly(NoticeOn.Year, NoticeOn.Month, 1)))
        {
            return HrErrors.Invalid("Pay can wait from the month of the notice up to the month of the last day.");
        }

        if (note?.Trim().Length > MaxText)
        {
            return HrErrors.Invalid($"A note has at most {MaxText} characters.");
        }

        (LastDay, HoldFrom, Note) = (lastDay, holdFrom, string.IsNullOrWhiteSpace(note) ? null : note.Trim());
        return employee.SetNotice(lastDay);
    }

    public Result AddItem(string? area, string? name)
    {
        if (ClearedAt is not null || WithdrawnAt is not null)
        {
            return HrErrors.LeavingClosed(Number);
        }

        var made = ClearanceCheck.Create(_items.Count + 1, area, name);
        if (made.IsFailure || _items.Count >= 200)
        {
            return made.IsFailure ? made.Error : HrErrors.Invalid("At most 200 things to clear.");
        }

        _items.Add(new ClearanceItem(Id, _items.Count + 1, made.Value.Area, made.Value.Name));
        return Result.Success();
    }

    public Result Decide(Guid itemId, ClearanceState state, decimal? amount, string? note, string by, DateTimeOffset now)
    {
        if (ClearedAt is not null || WithdrawnAt is not null)
        {
            return HrErrors.LeavingClosed(Number);
        }

        return _items.SingleOrDefault(i => i.Id == itemId) is { } item ? item.Decide(state, amount, note, by, now) : HrErrors.NotFound("What is to be cleared");
    }

    /// <summary>After the last day, once everything is decided.</summary>
    public Result Clear(string by, DateOnly today, DateTimeOffset now)
    {
        if (ClearedAt is not null || WithdrawnAt is not null)
        {
            return HrErrors.LeavingClosed(Number);
        }

        if (LastDay > today || _items.Any(i => i.State == ClearanceState.Open))
        {
            return HrErrors.LeavingNotReady;
        }

        (ClearedAt, ClearedBy) = (now, by);
        return Result.Success();
    }

    /// <summary>They stay after all.</summary>
    public Result Withdraw(Employee employee, string? reason, string by, DateTimeOffset now)
    {
        if (ClearedAt is not null || WithdrawnAt is not null)
        {
            return HrErrors.LeavingClosed(Number);
        }

        if (reason?.Trim() is not { Length: > 0 and <= MaxText } why)
        {
            return HrErrors.Invalid($"Say why they stay (at most {MaxText} characters).");
        }

        (WithdrawnAt, WithdrawnBy, WithdrawReason) = (now, by, why);
        return employee.SetNotice(null);
    }
}

public sealed class ClearanceItem : Entity
{
    private ClearanceItem() { } // EF Core

    internal ClearanceItem(Guid departureId, int lineNo, string area, string name) => (DepartureId, LineNo, Area, Name) = (departureId, lineNo, area, name);

    public Guid DepartureId { get; private set; }

    public int LineNo { get; private set; }

    /// <summary>Who has to say so: "ICT", "Stores", "Finance".</summary>
    public string Area { get; private set; } = string.Empty;

    /// <summary>"Laptop Dell 5400, serial 8XK2".</summary>
    public string Name { get; private set; } = string.Empty;

    public ClearanceState State { get; private set; }

    public decimal Amount { get; private set; }

    public string? Note { get; private set; }

    public string? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    internal Result Decide(ClearanceState state, decimal? amount, string? note, string by, DateTimeOffset now)
    {
        var charge = state == ClearanceState.Charged;
        if (charge ? amount is not > 0 || amount > 1_000_000_000 || decimal.Round(amount.Value, 2) != amount : amount is not (null or 0))
        {
            return HrErrors.Invalid("What was not given back has an amount above 0, with at most two decimals; the rest has none.");
        }

        if (note?.Trim().Length > Departure.MaxText)
        {
            return HrErrors.Invalid($"A note has at most {Departure.MaxText} characters.");
        }

        (State, Amount, Note) = (state, charge ? amount!.Value : 0, string.IsNullOrWhiteSpace(note) ? null : note.Trim());
        DecidedBy = state == ClearanceState.Open ? null : by;
        DecidedAt = state == ClearanceState.Open ? null : now;
        return Result.Success();
    }
}

/// <summary>What everybody who leaves has to clear; copied when the notice is entered.</summary>
public sealed class ClearanceCheck : AuditableEntity
{
    private ClearanceCheck() { } // EF Core

    public int LineNo { get; private set; }

    public string Area { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public static Result<ClearanceCheck> Create(int lineNo, string? area, string? name) =>
        area?.Trim() is { Length: > 0 and <= 50 } a && name?.Trim() is { Length: > 0 and <= 150 } n
            ? new ClearanceCheck { LineNo = lineNo, Area = a, Name = n }
            : HrErrors.Invalid("Say who checks (at most 50 characters) and what (at most 150).");
}
