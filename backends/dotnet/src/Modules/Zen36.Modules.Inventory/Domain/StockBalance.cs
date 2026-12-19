using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Domain;

/// <summary>On hand and value of one item in one warehouse. Average cost = Value / Quantity. Never negative.</summary>
public sealed class StockBalance : Entity
{
    private StockBalance() { } // EF Core

    internal StockBalance(Guid itemId, Guid warehouseId)
    {
        ItemId = itemId;
        WarehouseId = warehouseId;
    }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal Value { get; private set; }

    /// <summary>Date of the latest movement: stock posts in date order so averages stay right.</summary>
    public DateOnly? LastMoveDate { get; private set; }

    public decimal AverageCost => Quantity == 0 ? 0 : Value / Quantity;

    internal void Apply(DateOnly date, decimal quantity, decimal value)
    {
        Quantity += quantity;
        Value = Quantity == 0 ? 0 : Value + value;
        LastMoveDate = LastMoveDate is { } last && last > date ? last : date;
    }

    /// <summary>For tests and fakes: a balance as it would be loaded.</summary>
    public static StockBalance Opening(Guid itemId, Guid warehouseId, decimal quantity, decimal value, DateOnly? lastMove) =>
        new(itemId, warehouseId) { Quantity = quantity, Value = value, LastMoveDate = lastMove };
}

/// <summary>Stock card row: one item's movement in one warehouse. Written once, never changed.</summary>
public sealed class StockMove : Entity
{
    private StockMove() { } // EF Core

    internal StockMove(StockDocument document, Guid itemId, Guid warehouseId, decimal quantity, decimal value, StockBalance after)
    {
        DocumentId = document.Id;
        DocumentNumber = document.Number;
        Kind = document.Kind;
        Date = document.Date;
        ItemId = itemId;
        WarehouseId = warehouseId;
        Quantity = quantity;
        Value = value;
        QuantityAfter = after.Quantity;
        ValueAfter = after.Value;
    }

    public Guid DocumentId { get; private set; }

    public string DocumentNumber { get; private set; } = string.Empty;

    public StockDocumentKind Kind { get; private set; }

    public DateOnly Date { get; private set; }

    public Guid ItemId { get; private set; }

    public Guid WarehouseId { get; private set; }

    /// <summary>Signed: positive in, negative out.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>Signed, like <see cref="Quantity"/>.</summary>
    public decimal Value { get; private set; }

    public decimal QuantityAfter { get; private set; }

    public decimal ValueAfter { get; private set; }
}
