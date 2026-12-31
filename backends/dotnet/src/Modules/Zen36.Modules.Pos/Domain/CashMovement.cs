using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Domain;

public enum CashDirection
{
    In,
    Out,
}

/// <summary>
/// Why cash goes into or out of a drawer other than by selling, such as "To the safe" or "Milk for the tea". The manager ties it
/// to a ledger account and may cap one amount; the cashier only picks it.
/// </summary>
public sealed class CashReason : AuditableEntity
{
    private CashReason() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public CashDirection Direction { get; private set; }

    public string AccountCode { get; private set; } = string.Empty;

    /// <summary>The most at one time; null: any amount.</summary>
    public decimal? Limit { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<CashReason> Create(string code, string name, CashDirection direction, string accountCode, decimal? limit)
    {
        if (!PosErrors.CodeOk(code) || !PosErrors.Required(name, 100) || !PosErrors.Required(accountCode, 20))
        {
            return PosErrors.TextInvalid;
        }

        if (limit is { } most && (most == 0 || !PosErrors.Money(most)))
        {
            return PosErrors.AmountInvalid;
        }

        return new CashReason { Code = code.Trim().ToUpperInvariant(), Name = name.Trim(), Direction = direction, AccountCode = accountCode.Trim(), Limit = limit, IsActive = true };
    }

    public void SetActive(bool active) => IsActive = active;
}

/// <summary>Cash put into or taken out of the drawer during a shift. It changes what the drawer should hold, and is booked with the shift.</summary>
public sealed class CashMovement : AuditableEntity
{
    private CashMovement() { } // EF Core

    public Guid ShiftId { get; private set; }

    /// <summary>The till's own id: sent twice, recorded once.</summary>
    public string ClientReference { get; private set; } = string.Empty;

    public string ReasonCode { get; private set; } = string.Empty;

    public string ReasonName { get; private set; } = string.Empty;

    public CashDirection Direction { get; private set; }

    public string AccountCode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    /// <summary>Who got it, or the number of the slip.</summary>
    public string? Note { get; private set; }

    /// <summary>Filled when it was a mistake; it then counts for nothing.</summary>
    public string? VoidReason { get; private set; }

    public bool IsVoided => VoidReason is not null;

    /// <summary>What the drawer should hold is not checked: a refusal would tell the cashier, who has to count blind.</summary>
    public static Result<CashMovement> Record(Shift shift, CashReason reason, string clientReference, decimal amount, string? note)
    {
        var cleaned = PosErrors.Clean(note, 200, out var ok);
        if (!ok || !PosErrors.Required(clientReference, 100))
        {
            return PosErrors.TextInvalid;
        }

        if (amount == 0 || !PosErrors.Money(amount))
        {
            return PosErrors.AmountInvalid;
        }

        if (reason.Limit is { } limit && amount > limit)
        {
            return PosErrors.CashOverLimit(reason.Name, limit);
        }

        var moved = shift.MoveCash(reason.Direction, amount);
        if (moved.IsFailure)
        {
            return moved.Error;
        }

        return new CashMovement
        {
            ShiftId = shift.Id, ClientReference = clientReference.Trim(), ReasonCode = reason.Code, ReasonName = reason.Name, Direction = reason.Direction,
            AccountCode = reason.AccountCode, Amount = amount, Note = cleaned,
        };
    }

    public Result Void(Shift shift, string why)
    {
        if (IsVoided)
        {
            return PosErrors.CashMovementVoided;
        }

        if (!PosErrors.Required(why, 500))
        {
            return PosErrors.TextInvalid;
        }

        var moved = shift.MoveCash(Direction, -Amount);
        if (moved.IsSuccess)
        {
            VoidReason = why.Trim();
        }

        return moved;
    }
}
