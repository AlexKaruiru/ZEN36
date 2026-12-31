using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Domain;

public enum HeldSaleStatus
{
    Held,
    Recalled,
    Discarded,
}

/// <summary>
/// A basket set aside while its customer fetches something, so that the next one can be served. Not a sale: no receipt number,
/// no stock and no money. Any till of the same warehouse can recall it, once. Kept for good, also when discarded: taking the
/// cash and then discarding the basket is a known trick.
/// </summary>
public sealed class HeldSale : AuditableEntity
{
    public const int MaxLines = 500;

    private readonly List<HeldSaleLine> _lines = [];

    private HeldSale() { } // EF Core

    public Guid ShiftId { get; private set; }

    public string TillCode { get; private set; } = string.Empty;

    public string WarehouseCode { get; private set; } = string.Empty;

    /// <summary>The till's own id of the basket: sent twice, held once.</summary>
    public string ClientReference { get; private set; } = string.Empty;

    /// <summary>What the cashier will know it by, such as "Red jacket".</summary>
    public string? Note { get; private set; }

    public HeldSaleStatus Status { get; private set; }

    /// <summary>The shift that recalled or discarded it.</summary>
    public Guid? EndedShiftId { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public string? EndedBy { get; private set; }

    public IReadOnlyList<HeldSaleLine> Lines => _lines;

    public static Result<HeldSale> Create(Shift shift, string warehouseCode, string clientReference, string? note, IReadOnlyList<HeldSaleLine> lines)
    {
        var cleaned = PosErrors.Clean(note, 100, out var ok);
        if (!ok || !PosErrors.Required(clientReference, 100))
        {
            return PosErrors.TextInvalid;
        }

        if (lines.Count is 0 or > MaxLines)
        {
            return PosErrors.HeldSaleEmpty;
        }

        if (shift.Status != ShiftStatus.Open)
        {
            return PosErrors.ShiftClosed(shift.Number);
        }

        var held = new HeldSale { ShiftId = shift.Id, TillCode = shift.TillCode, WarehouseCode = warehouseCode, ClientReference = clientReference.Trim(), Note = cleaned };
        foreach (var line in lines)
        {
            line.HeldSaleId = held.Id;
            held._lines.Add(line);
        }

        return held;
    }

    /// <summary>Recalled again by the same shift is fine: the answer to the first time may have been lost.</summary>
    public Result Recall(Shift shift, string userName, DateTimeOffset now) =>
        Status == HeldSaleStatus.Recalled && EndedShiftId == shift.Id && shift.Status == ShiftStatus.Open ? Result.Success() : End(HeldSaleStatus.Recalled, shift, userName, now);

    public Result Discard(Shift shift, string userName, DateTimeOffset now) => End(HeldSaleStatus.Discarded, shift, userName, now);

    private Result End(HeldSaleStatus status, Shift shift, string userName, DateTimeOffset now)
    {
        if (shift.Status != ShiftStatus.Open)
        {
            return PosErrors.ShiftClosed(shift.Number);
        }

        if (Status != HeldSaleStatus.Held)
        {
            return PosErrors.HeldSaleGone;
        }

        (Status, EndedShiftId, EndedAt, EndedBy) = (status, shift.Id, now, userName);
        return Result.Success();
    }
}

public sealed class HeldSaleLine : Entity
{
    private HeldSaleLine() { } // EF Core

    public Guid HeldSaleId { get; internal set; }

    public int LineNo { get; private set; }

    public string ItemCode { get; private set; } = string.Empty;

    /// <summary>Null: units.</summary>
    public string? Pack { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public string? TaxCode { get; private set; }

    /// <summary>The cashier chose this price or tax over the item's fixed one; otherwise the price of the day it is recalled counts.</summary>
    public bool PriceChanged { get; private set; }

    public static Result<HeldSaleLine> Create(int lineNo, string itemCode, string? pack, decimal quantity, decimal unitPrice, string? taxCode, bool priceChanged)
    {
        var packName = PosErrors.Clean(pack, 20, out var packOk);
        var tax = PosErrors.Clean(taxCode, 20, out var taxOk);
        if (!PosErrors.Required(itemCode, 30) || !packOk || !taxOk)
        {
            return PosErrors.TextInvalid;
        }

        if (quantity <= 0 || decimal.Round(quantity, 4) != quantity || !PosErrors.Money(unitPrice))
        {
            return PosErrors.AmountInvalid;
        }

        return new HeldSaleLine
        {
            LineNo = lineNo, ItemCode = itemCode.Trim().ToUpperInvariant(), Pack = packName, Quantity = quantity, UnitPrice = unitPrice, TaxCode = tax?.ToUpperInvariant(),
            PriceChanged = priceChanged,
        };
    }
}
