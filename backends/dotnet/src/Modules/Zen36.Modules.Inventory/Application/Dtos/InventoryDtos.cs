using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Inventory.Application.Dtos;

/// <param name="ChangedAt">Of the record as the checker saw it; refused when it was corrected since. Null: not checked.</param>
public sealed record ApprovalDecisionRequest(string? Remarks, DateTimeOffset? ChangedAt = null);

/// <param name="Type">Asset, Liability, Equity, Income or Expense.</param>
public sealed record StockAccountDto(string Code, string Name, string Type);

public sealed record WarehouseDto(Guid Id, string Code, string Name, bool IsActive, bool IsTransit);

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

/// <param name="Travels">Transfers: the goods are on the way until they are received on arrival; false: they are there at once.</param>
public sealed record CreateStockDocumentRequest(
    StockDocumentKind Kind, DateOnly Date, string WarehouseCode, string? ToWarehouseCode, string? ContraAccountCode,
    string? Reference, string? Notes, IReadOnlyList<StockDocumentLineRequest> Lines, bool Travels = false);

/// <param name="Missing">Arrivals: written off, as it will not come any more.</param>
public sealed record StockDocumentLineDto(
    Guid ItemId, string ItemCode, decimal Quantity, decimal? UnitCost, decimal? QuantityChange, decimal? Value, IReadOnlyList<BatchQuantityDto> Batches, decimal? AddedCost, decimal Missing);

/// <param name="TransferId">Arrivals: the transfer whose goods came in; its number is the reference.</param>
public sealed record StockDocumentDto(
    Guid Id, string Number, StockDocumentKind Kind, DateOnly Date, string WarehouseCode, string? ToWarehouseCode, string? ContraAccountCode,
    string? Reference, string? Notes, decimal? TotalValue, ApprovalStatus Status, Guid? JournalId, DateTimeOffset? PostedAt, string? PostingError,
    string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt, string? ChangedBy, DateTimeOffset ChangedAt, IReadOnlyList<StockDocumentLineDto> Lines, string? Party,
    bool Travels, Guid? TransferId);

/// <param name="WarehouseCode">Null: where they were sent; else the warehouse they left, when they are turned back.</param>
public sealed record CreateArrivalRequest(Guid TransferId, DateOnly Date, string? WarehouseCode, string? Notes, IReadOnlyList<ArrivalLineRequest> Lines);

/// <param name="Quantity">Came in.</param>
/// <param name="Missing">Will not come any more: written off to the item's adjustment account.</param>
/// <param name="Batches">May be left out: what expires first came in.</param>
public sealed record ArrivalLineRequest(string ItemCode, decimal Quantity, decimal Missing, IReadOnlyList<ArrivalBatchRequest>? Batches = null);

public sealed record ArrivalBatchRequest(string Batch, decimal Quantity, decimal Missing);

/// <summary>A transfer whose goods travel. Value: of what is still on the way.</summary>
public sealed record OnTheWayDto(
    Guid TransferId, string Number, DateOnly Date, string WarehouseCode, string ToWarehouseCode, string? Reference, string? Notes, decimal Value,
    IReadOnlyList<OnTheWayLineDto> Lines, IReadOnlyList<ArrivalDto> Arrivals);

/// <summary>Sent = arrived + missing + waiting (on arrivals that are not approved yet) + left.</summary>
/// <param name="Batches">Of what is left.</param>
public sealed record OnTheWayLineDto(
    string ItemCode, string ItemName, string Unit, decimal Sent, decimal Arrived, decimal Missing, decimal Waiting, decimal Left, IReadOnlyList<BatchQuantityDto> Batches);

public sealed record ArrivalDto(Guid Id, string Number, DateOnly Date, string WarehouseCode, ApprovalStatus Status, bool Posted, bool AnyMissing);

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
    public static WarehouseDto ToDto(this Warehouse w) => new(w.Id, w.Code, w.Name, w.IsActive, w.IsTransit);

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
        d.Lines.Select(l => new StockDocumentLineDto(l.ItemId, l.ItemCode, l.Quantity, l.UnitCost, l.QuantityChange, l.Value, l.Batches.ToDtos(), l.AddedCost, l.Missing)).ToList(), d.Party,
        d.Travels, d.Kind == StockDocumentKind.Arrival ? d.ReversesId : null);

    /// <param name="arrivals">All but the rejected ones.</param>
    public static OnTheWayDto ToOnTheWay(this StockDocument transfer, IReadOnlyList<StockDocument> arrivals, IReadOnlyDictionary<Guid, Item> items)
    {
        var left = OnTheWay.Of(transfer, arrivals).ToDictionary(l => l.ItemId);
        var posted = arrivals.Where(a => a.IsPosted).SelectMany(a => a.Lines).ToLookup(l => l.ItemId);
        var waiting = arrivals.Where(a => !a.IsPosted).SelectMany(a => a.Lines).ToLookup(l => l.ItemId);
        return new OnTheWayDto(
            transfer.Id, transfer.Number, transfer.Date, transfer.WarehouseCode, transfer.ToWarehouseCode!, transfer.Reference, transfer.Notes, left.Values.Sum(l => l.Value),
            transfer.Lines.OrderBy(l => l.ItemCode, StringComparer.Ordinal).Select(l => new OnTheWayLineDto(
                l.ItemCode, items[l.ItemId].Name, items[l.ItemId].Unit, l.Quantity, posted[l.ItemId].Sum(a => a.Quantity), posted[l.ItemId].Sum(a => a.Missing),
                waiting[l.ItemId].Sum(a => a.Quantity + a.Missing), left[l.ItemId].Quantity,
                left[l.ItemId].Batches.Select(b => new BatchQuantityDto(b.Code, b.ExpiryDate, b.Quantity)).ToList())).ToList(),
            arrivals.OrderBy(a => a.Number, StringComparer.Ordinal)
                .Select(a => new ArrivalDto(a.Id, a.Number, a.Date, a.WarehouseCode, a.Status, a.IsPosted, a.Lines.Any(l => l.Missing > 0))).ToList());
    }

    private static List<BatchQuantityDto> ToDtos(this IEnumerable<StockDocumentLineBatch> batches) =>
        batches.OrderBy(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.Code, StringComparer.Ordinal).Select(b => new BatchQuantityDto(b.Code, b.ExpiryDate, b.Quantity)).ToList();
}
