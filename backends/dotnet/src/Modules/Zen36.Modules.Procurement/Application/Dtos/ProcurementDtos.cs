using Zen36.Modules.Procurement.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Application.Dtos;

/// <param name="ChangedAt">Of the record as the checker saw it; refused when it was corrected since. Null: not checked.</param>
public sealed record ApprovalDecisionRequest(string? Remarks, DateTimeOffset? ChangedAt = null);

/// <summary>A stock line has an item code; a service line an expense (or asset) account. Not both.</summary>
public sealed record OrderLineRequest(string? ItemCode, string? ExpenseAccountCode, string Description, decimal Quantity, decimal UnitPrice, string? TaxCode);

public sealed record CreatePurchaseOrderRequest(
    string SupplierCode, DateOnly OrderDate, DateOnly? ExpectedDate, string? WarehouseCode, string? Reference, string? Notes, IReadOnlyList<OrderLineRequest> Lines);

public sealed record PurchaseOrderLineDto(
    int LineNo, string? ItemCode, string? ExpenseAccountCode, string Description, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal Net, decimal Received, decimal Invoiced, decimal Returned);

public sealed record PurchaseOrderDto(
    Guid Id, string Number, string SupplierCode, string SupplierName, string CurrencyCode, DateOnly OrderDate, DateOnly? ExpectedDate, string? WarehouseCode,
    string? Reference, string? Notes, OrderState State, decimal NetTotal, ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt, string? ChangedBy, DateTimeOffset ChangedAt,
    IReadOnlyList<PurchaseOrderLineDto> Lines);

public sealed record ReceiptLineRequest(int LineNo, decimal Quantity);

/// <param name="ExpiryDate">Last day it may be used or sold; null: it does not expire.</param>
public sealed record BatchQuantityDto(string Batch, DateOnly? ExpiryDate, decimal Quantity);

/// <param name="Batches">For items kept in batches, together the quantity.</param>
public sealed record GoodsReceiptLineRequest(int LineNo, decimal Quantity, IReadOnlyList<BatchQuantityDto>? Batches = null);

/// <param name="ShipmentId">The file they came with; the order must be on it.</param>
public sealed record CreateGoodsReceiptRequest(Guid OrderId, DateOnly Date, string? Notes, IReadOnlyList<GoodsReceiptLineRequest> Lines, Guid? ShipmentId = null);

/// <param name="UnitPrice">In the currency of the order.</param>
/// <param name="UnitCost">What one unit costs in stock, in the base currency; null for a service, or not posted yet.</param>
public sealed record GoodsReceiptLineDto(int OrderLineNo, string? ItemCode, string Description, decimal Quantity, decimal UnitPrice, decimal? UnitCost, IReadOnlyList<BatchQuantityDto> Batches);

public sealed record GoodsReceiptDto(
    Guid Id, string Number, Guid OrderId, string OrderNumber, DateOnly Date, string? WarehouseCode, string? Notes, string? StockDocumentNumber,
    DateTimeOffset? PostedAt, string? PostingError, ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt, decimal? ExchangeRate, DateOnly? RateDate, Guid? ShipmentId, string? ShipmentNumber,
    IReadOnlyList<GoodsReceiptLineDto> Lines);

public sealed record InvoiceLineRequest(int LineNo, decimal Quantity, decimal UnitPrice);

public sealed record CreateSupplierInvoiceRequest(Guid OrderId, string SupplierInvoiceNumber, DateOnly InvoiceDate, IReadOnlyList<InvoiceLineRequest> Lines);

public sealed record SupplierInvoiceLineDto(int OrderLineNo, decimal Quantity, decimal UnitPrice);

public sealed record SupplierInvoiceDto(
    Guid Id, string Number, Guid OrderId, string OrderNumber, string SupplierCode, string SupplierInvoiceNumber, DateOnly InvoiceDate,
    Guid BillId, string BillNumber, decimal GrossTotal, string CreatedBy, DateTimeOffset CreatedAt, IReadOnlyList<SupplierInvoiceLineDto> Lines);

/// <param name="InvoiceId">The supplier invoice to debit; null when it was not invoiced yet.</param>
public sealed record CreatePurchaseReturnRequest(Guid ReceiptId, Guid? InvoiceId, DateOnly Date, string Reason, IReadOnlyList<ReceiptLineRequest> Lines);

public sealed record PurchaseReturnLineDto(int OrderLineNo, string? ItemCode, string Description, decimal Quantity, decimal UnitPrice);

public sealed record PurchaseReturnDto(
    Guid Id, string Number, Guid OrderId, string OrderNumber, string SupplierCode, Guid ReceiptId, string ReceiptNumber, Guid? InvoiceId, string? InvoiceNumber,
    DateOnly Date, string Reason, Guid? DebitNoteId, string? DebitNoteNumber, string? StockDocumentNumber, DateTimeOffset? PostedAt, string? PostingError,
    ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<PurchaseReturnLineDto> Lines);

/// <param name="Amount">Base currency, without tax that is claimed back.</param>
/// <param name="ItemCode">Only for this item; null: shared over all.</param>
public sealed record LandedCostLineDto(string Description, decimal Amount, CostBasis Basis, string? ItemCode = null);

public sealed record CreateLandedCostRequest(IReadOnlyList<Guid> ReceiptIds, DateOnly Date, string? Reference, string? Notes, IReadOnlyList<LandedCostLineDto> Costs);

public sealed record LandedCostReceiptDto(Guid ReceiptId, string ReceiptNumber, string OrderNumber);

/// <param name="Weight">Of the whole quantity, in kg.</param>
/// <param name="Share">Its part of the costs.</param>
public sealed record LandedCostItemDto(
    string ItemCode, string Description, decimal Quantity, decimal Value, decimal? Weight, decimal Share, decimal UnitCost, decimal LandedUnitCost);

/// <param name="InStock">Added to the value of the stock; the rest was for goods that are gone.</param>
public sealed record LandedCostDto(
    Guid Id, string Number, DateOnly Date, string? Reference, string? Notes, string WarehouseCode, decimal Total, decimal? InStock, string? StockDocumentNumber,
    DateTimeOffset? PostedAt, string? PostingError, ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<LandedCostReceiptDto> Receipts, IReadOnlyList<LandedCostLineDto> Costs, IReadOnlyList<LandedCostItemDto> Items);

internal static class ProcMappings
{
    public static LandedCostDto ToDto(this LandedCost c) => new(
        c.Id, c.Number, c.Date, c.Reference, c.Notes, c.WarehouseCode, c.Total, c.InStock, c.StockDocumentNumber, c.PostedAt, c.PostingError,
        c.Status, c.VerifiedBy, c.VerifiedAt, c.VerifierRemarks, c.CreatedBy, c.CreatedAt,
        c.Receipts.OrderBy(r => r.ReceiptNumber, StringComparer.Ordinal).Select(r => new LandedCostReceiptDto(r.ReceiptId, r.ReceiptNumber, r.OrderNumber)).ToList(),
        c.Costs.OrderBy(l => l.LineNo).Select(l => new LandedCostLineDto(l.Description, l.Amount, l.Basis, l.ItemCode)).ToList(),
        c.Items.OrderBy(i => i.ItemCode, StringComparer.Ordinal).Select(i => new LandedCostItemDto(
            i.ItemCode, i.Description, i.Quantity, i.Value, i.Quantity * i.UnitWeight, i.Share, PerUnit(i.Value, i.Quantity), PerUnit(i.Value + i.Share, i.Quantity))).ToList());

    internal static decimal PerUnit(decimal amount, decimal quantity) => decimal.Round(amount / quantity, 4, MidpointRounding.AwayFromZero);

    public static PurchaseReturnDto ToDto(this PurchaseReturn r) => new(
        r.Id, r.Number, r.OrderId, r.OrderNumber, r.SupplierCode, r.ReceiptId, r.ReceiptNumber, r.InvoiceId, r.InvoiceNumber,
        r.Date, r.Reason, r.DebitNoteId, r.DebitNoteNumber, r.StockDocumentNumber, r.PostedAt, r.PostingError,
        r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CreatedBy, r.CreatedAt,
        r.Lines.OrderBy(l => l.OrderLineNo).Select(l => new PurchaseReturnLineDto(l.OrderLineNo, l.ItemCode, l.Description, l.Quantity, l.UnitPrice)).ToList());

    public static PurchaseOrderDto ToDto(this PurchaseOrder o) => new(
        o.Id, o.Number, o.SupplierCode, o.SupplierName, o.CurrencyCode, o.OrderDate, o.ExpectedDate, o.WarehouseCode, o.Reference, o.Notes, o.State, o.NetTotal,
        o.Status, o.VerifiedBy, o.VerifiedAt, o.VerifierRemarks, o.CreatedBy, o.CreatedAt, o.Maker, o.ChangedAt,
        o.Lines.OrderBy(l => l.LineNo).Select(l => new PurchaseOrderLineDto(
            l.LineNo, l.ItemCode, l.ExpenseAccountCode, l.Description, l.Quantity, l.UnitPrice, l.TaxCode, l.Net, l.Received, l.Invoiced, l.Returned)).ToList());

    public static GoodsReceiptDto ToDto(this GoodsReceipt r) => new(
        r.Id, r.Number, r.OrderId, r.OrderNumber, r.Date, r.WarehouseCode, r.Notes, r.StockDocumentNumber, r.PostedAt, r.PostingError,
        r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CreatedBy, r.CreatedAt, r.ExchangeRate, r.RateDate, r.ShipmentId, r.ShipmentNumber,
        r.Lines.OrderBy(l => l.OrderLineNo).Select(l => new GoodsReceiptLineDto(
            l.OrderLineNo, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, r.IsPosted && l.ItemCode is not null ? r.UnitCost(l) : null,
            l.Batches.OrderBy(b => b.ExpiryDate ?? DateOnly.MaxValue).ThenBy(b => b.Code, StringComparer.Ordinal).Select(b => new BatchQuantityDto(b.Code, b.ExpiryDate, b.Quantity)).ToList())).ToList());

    public static SupplierInvoiceDto ToDto(this SupplierInvoice i) => new(
        i.Id, i.Number, i.OrderId, i.OrderNumber, i.SupplierCode, i.SupplierInvoiceNumber, i.InvoiceDate, i.BillId, i.BillNumber, i.GrossTotal,
        i.CreatedBy, i.CreatedAt, i.Lines.OrderBy(l => l.OrderLineNo).Select(l => new SupplierInvoiceLineDto(l.OrderLineNo, l.Quantity, l.UnitPrice)).ToList());
}
