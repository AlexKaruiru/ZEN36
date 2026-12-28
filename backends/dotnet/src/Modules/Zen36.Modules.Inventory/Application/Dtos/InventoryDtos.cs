using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Inventory.Application.Dtos;

/// <param name="ChangedAt">Of the record as the checker saw it; refused when it was corrected since. Null: not checked.</param>
public sealed record ApprovalDecisionRequest(string? Remarks, DateTimeOffset? ChangedAt = null);

/// <param name="Type">Asset, Liability, Equity, Income or Expense.</param>
public sealed record StockAccountDto(string Code, string Name, string Type);

public sealed record WarehouseDto(Guid Id, string Code, string Name, bool IsActive);

public sealed record CreateWarehouseRequest(string Code, string Name);

public sealed record UpdateWarehouseRequest(string Name, bool IsActive);

public sealed record ItemDto(
    Guid Id, string Code, string Name, string Unit, string InventoryAccountCode, string AdjustmentAccountCode, decimal? ReorderLevel, bool IsActive);

public sealed record CreateItemRequest(string Code, string Name, string Unit, string InventoryAccountCode, string AdjustmentAccountCode, decimal? ReorderLevel);

/// <summary>Accounts can change only while the item has no stock.</summary>
public sealed record UpdateItemRequest(string Name, string Unit, decimal? ReorderLevel, bool IsActive, string InventoryAccountCode, string AdjustmentAccountCode);

/// <param name="Quantity">Moved quantity; for a count, the counted quantity.</param>
/// <param name="UnitCost">Receipts: required. Counts: optional, used for found stock when the warehouse has none to take a cost from.</param>
public sealed record StockDocumentLineRequest(string ItemCode, decimal Quantity, decimal? UnitCost);

public sealed record CreateStockDocumentRequest(
    StockDocumentKind Kind, DateOnly Date, string WarehouseCode, string? ToWarehouseCode, string? ContraAccountCode,
    string? Reference, string? Notes, IReadOnlyList<StockDocumentLineRequest> Lines);

public sealed record StockDocumentLineDto(Guid ItemId, string ItemCode, decimal Quantity, decimal? UnitCost, decimal? QuantityChange, decimal? Value);

public sealed record StockDocumentDto(
    Guid Id, string Number, StockDocumentKind Kind, DateOnly Date, string WarehouseCode, string? ToWarehouseCode, string? ContraAccountCode,
    string? Reference, string? Notes, decimal? TotalValue, ApprovalStatus Status, Guid? JournalId, DateTimeOffset? PostedAt, string? PostingError,
    string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt, string? ChangedBy, DateTimeOffset ChangedAt, IReadOnlyList<StockDocumentLineDto> Lines);

public sealed record StockBalanceDto(
    string ItemCode, string ItemName, string Unit, string WarehouseCode, decimal Quantity, decimal Value, decimal AverageCost, DateOnly? LastMoveDate);

public sealed record StockMoveDto(
    DateOnly Date, Guid DocumentId, string DocumentNumber, StockDocumentKind Kind, string WarehouseCode, decimal Quantity, decimal Value, decimal QuantityAfter, decimal ValueAfter);

public sealed record ReorderRowDto(string ItemCode, string ItemName, string Unit, decimal OnHand, decimal ReorderLevel);

internal static class InvMappings
{
    public static WarehouseDto ToDto(this Warehouse w) => new(w.Id, w.Code, w.Name, w.IsActive);

    public static ItemDto ToDto(this Item i) =>
        new(i.Id, i.Code, i.Name, i.Unit, i.InventoryAccountCode, i.AdjustmentAccountCode, i.ReorderLevel, i.IsActive);

    public static StockDocumentDto ToDto(this StockDocument d) => new(
        d.Id, d.Number, d.Kind, d.Date, d.WarehouseCode, d.ToWarehouseCode, d.ContraAccountCode, d.Reference, d.Notes, d.TotalValue,
        d.Status, d.JournalId, d.PostedAt, d.PostingError, d.VerifiedBy, d.VerifiedAt, d.VerifierRemarks, d.CreatedBy, d.CreatedAt, d.Maker, d.ChangedAt,
        d.Lines.Select(l => new StockDocumentLineDto(l.ItemId, l.ItemCode, l.Quantity, l.UnitCost, l.QuantityChange, l.Value)).ToList());
}
