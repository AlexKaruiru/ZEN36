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
    Guid Id, string Code, string Name, string Unit, string InventoryAccountCode, string AdjustmentAccountCode, decimal? ReorderLevel, bool IsActive,
    string? GroupCode, decimal? Price, string? TaxCode, IReadOnlyList<string> Barcodes, IReadOnlyList<ItemPackDto> Packs, bool TracksBatches, decimal? Weight);

/// <param name="Price">Of the whole pack, tax included; null: the unit price times the quantity.</param>
public sealed record ItemPackDto(string Name, decimal Quantity, decimal? Price, IReadOnlyList<string>? Barcodes);

/// <param name="Price">Selling price of one unit, tax included.</param>
public sealed record CreateItemRequest(
    string Code, string Name, string Unit, string InventoryAccountCode, string AdjustmentAccountCode, decimal? ReorderLevel,
    string? GroupCode = null, decimal? Price = null, string? TaxCode = null, string? Barcode = null, bool? TracksBatches = null, decimal? Weight = null);

/// <summary>Replaces all of it.</summary>
public sealed record ItemSellingRequest(
    string? GroupCode, decimal? Price, string? TaxCode, IReadOnlyList<string>? Barcodes, IReadOnlyList<ItemPackDto>? Packs);

public sealed record ItemTaxCodeDto(string Code, string Name, decimal Rate);

public sealed record ItemGroupDto(Guid Id, string Code, string Name, bool IsActive);

public sealed record CreateItemGroupRequest(string Code, string Name);

public sealed record UpdateItemGroupRequest(string Name, bool IsActive);

/// <summary>Accounts and batches can change only while the item has no stock.</summary>
/// <param name="TracksBatches">Null: leave as it is.</param>
public sealed record UpdateItemRequest(string Name, string Unit, decimal? ReorderLevel, bool IsActive, string InventoryAccountCode, string AdjustmentAccountCode, bool? TracksBatches = null, decimal? Weight = null);

/// <param name="ExpiryDate">Last day it may be used or sold; null: it does not expire.</param>
public sealed record BatchQuantityDto(string Batch, DateOnly? ExpiryDate, decimal Quantity);

/// <param name="Quantity">Moved quantity; for a count, the counted quantity.</param>
/// <param name="UnitCost">Receipts: required. Counts: optional, used for found stock when the warehouse has none to take a cost from.</param>
/// <param name="Batches">For items kept in batches. Issues and transfers may leave them out: what expires first goes.</param>
public sealed record StockDocumentLineRequest(string ItemCode, decimal Quantity, decimal? UnitCost, IReadOnlyList<BatchQuantityDto>? Batches = null);

public sealed record CreateStockDocumentRequest(
    StockDocumentKind Kind, DateOnly Date, string WarehouseCode, string? ToWarehouseCode, string? ContraAccountCode,
    string? Reference, string? Notes, IReadOnlyList<StockDocumentLineRequest> Lines);

public sealed record StockDocumentLineDto(
    Guid ItemId, string ItemCode, decimal Quantity, decimal? UnitCost, decimal? QuantityChange, decimal? Value, IReadOnlyList<BatchQuantityDto> Batches, decimal? AddedCost);

public sealed record StockDocumentDto(
    Guid Id, string Number, StockDocumentKind Kind, DateOnly Date, string WarehouseCode, string? ToWarehouseCode, string? ContraAccountCode,
    string? Reference, string? Notes, decimal? TotalValue, ApprovalStatus Status, Guid? JournalId, DateTimeOffset? PostedAt, string? PostingError,
    string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt, string? ChangedBy, DateTimeOffset ChangedAt, IReadOnlyList<StockDocumentLineDto> Lines, string? Party);

/// <param name="Reserved">Promised to approved sales orders and not delivered yet.</param>
public sealed record StockBalanceDto(
    string ItemCode, string ItemName, string Unit, string WarehouseCode, decimal Quantity, decimal Value, decimal AverageCost, DateOnly? LastMoveDate, decimal Reserved = 0);

public sealed record StockMoveDto(
    DateOnly Date, Guid DocumentId, string DocumentNumber, StockDocumentKind Kind, string WarehouseCode, decimal Quantity, decimal Value, decimal QuantityAfter, decimal ValueAfter);

/// <param name="DaysLeft">0: today is the last day; below 0: expired.</param>
public sealed record BatchOnHandDto(
    string ItemCode, string ItemName, string Unit, string Batch, DateOnly? ExpiryDate, int? DaysLeft, string WarehouseCode, decimal Quantity, decimal Value);

/// <param name="Quantity">Signed: positive in, negative out.</param>
public sealed record BatchMoveDto(
    DateOnly Date, Guid DocumentId, string DocumentNumber, StockDocumentKind Kind, string WarehouseCode, decimal Quantity, string? Reference, string? Party);

public sealed record ReorderRowDto(string ItemCode, string ItemName, string Unit, decimal OnHand, decimal ReorderLevel);

internal static class InvMappings
{
    public static WarehouseDto ToDto(this Warehouse w) => new(w.Id, w.Code, w.Name, w.IsActive);

    public static ItemDto ToDto(this Item i) =>
        new(i.Id, i.Code, i.Name, i.Unit, i.InventoryAccountCode, i.AdjustmentAccountCode, i.ReorderLevel, i.IsActive,
            i.GroupCode, i.Price, i.TaxCode, i.BarcodesOf(null),
            i.Packs.OrderBy(p => p.Quantity).Select(p => new ItemPackDto(p.Name, p.Quantity, p.Price, i.BarcodesOf(p.Name))).ToList(),
            i.TracksBatches, i.Weight);

    public static IReadOnlyList<string> BarcodesOf(this Item i, string? pack) =>
        i.Barcodes.Where(b => b.Pack == pack).Select(b => b.Code).Order(StringComparer.Ordinal).ToList();

    public static ItemGroupDto ToDto(this ItemGroup g) => new(g.Id, g.Code, g.Name, g.IsActive);

    public static StockDocumentDto ToDto(this StockDocument d) => new(
        d.Id, d.Number, d.Kind, d.Date, d.WarehouseCode, d.ToWarehouseCode, d.ContraAccountCode, d.Reference, d.Notes, d.TotalValue,
        d.Status, d.JournalId, d.PostedAt, d.PostingError, d.VerifiedBy, d.VerifiedAt, d.VerifierRemarks, d.CreatedBy, d.CreatedAt, d.Maker, d.ChangedAt,
        d.Lines.Select(l => new StockDocumentLineDto(l.ItemId, l.ItemCode, l.Quantity, l.UnitCost, l.QuantityChange, l.Value, l.Batches.ToDtos(), l.AddedCost)).ToList(), d.Party);

    private static List<BatchQuantityDto> ToDtos(this IEnumerable<StockDocumentLineBatch> batches) =>
        batches.OrderBy(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.Code, StringComparer.Ordinal).Select(b => new BatchQuantityDto(b.Code, b.ExpiryDate, b.Quantity)).ToList();
}
