using Zen36.Modules.Sales.Domain;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Application.Dtos;

/// <param name="ChangedAt">Of the record as the checker saw it; refused when it was corrected since. Null: not checked.</param>
public sealed record ApprovalDecisionRequest(string? Remarks, DateTimeOffset? ChangedAt = null);

/// <param name="AllowOverCredit">Approve although the customer owes too much or pays too late: needs sales.credit.override and remarks.</param>
public sealed record ApproveSalesOrderRequest(string? Remarks, DateTimeOffset? ChangedAt = null, bool AllowOverCredit = false);

/// <param name="Credit">Null when the company does not check credit.</param>
/// <param name="Stock">What still has to be delivered, by item.</param>
public sealed record SalesOrderChecksDto(OrderCreditDto? Credit, IReadOnlyList<OrderStockDto> Stock);

/// <summary>In the customer's currency, tax included. <c>Reason</c>: why it is stopped; null when it is not.</summary>
public sealed record OrderCreditDto(
    decimal? Limit, decimal Owes, decimal OtherOrders, decimal ThisOrder, decimal WouldOwe, decimal Overdue, int DaysLate, int DaysAllowed, bool OverLimit, bool TooLate, string? Reason);

/// <param name="Reserved">For orders approved before this one.</param>
public sealed record OrderStockDto(string ItemCode, decimal Needed, decimal OnHand, decimal Reserved, decimal Free, decimal Missing);

/// <summary>Every line has an income account; a stock line also has an item code.</summary>
/// <param name="UnitPrice">Before the discount.</param>
public sealed record OrderLineRequest(
    string? ItemCode, string IncomeAccountCode, string Description, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal DiscountPercent = 0);

/// <param name="QuoteId">Made from this quote, which is then accepted. Kept when the order is corrected.</param>
/// <param name="WithOffers">Takes off the offers of the day of the order, on lines at the customer's normal price. Made from a quote: what was quoted.</param>
public sealed record CreateSalesOrderRequest(
    string CustomerCode, DateOnly OrderDate, DateOnly? ExpectedDate, string? WarehouseCode, string? Reference, string? Notes, IReadOnlyList<OrderLineRequest> Lines,
    Guid? QuoteId = null, bool WithOffers = false);

/// <param name="BasePrice">Before the discount; <c>UnitPrice</c> is after it.</param>
/// <param name="AgreedPrice">What the customer pays by price list and terms; null: no price is kept.</param>
public sealed record SalesOrderLineDto(
    int LineNo, string? ItemCode, string IncomeAccountCode, string Description, decimal Quantity, decimal BasePrice, decimal DiscountPercent, decimal UnitPrice, decimal? AgreedPrice, string? TaxCode, decimal Net, decimal Delivered, decimal Invoiced, decimal Returned,
    string? OfferCode, string? OfferName);

public sealed record SalesOrderDto(
    Guid Id, string Number, string CustomerCode, string CustomerName, string CurrencyCode, DateOnly OrderDate, DateOnly? ExpectedDate, string? WarehouseCode,
    string? Reference, string? Notes, Guid? QuoteId, string? QuoteNumber, OrderState State, decimal NetTotal, ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt, string? ChangedBy, DateTimeOffset ChangedAt, IReadOnlyList<SalesOrderLineDto> Lines, string? CreditException);

public sealed record DeliveryLineRequest(int LineNo, decimal Quantity);

public sealed record CreateDeliveryRequest(Guid OrderId, DateOnly Date, string? Notes, IReadOnlyList<DeliveryLineRequest> Lines);

public sealed record DeliveryLineDto(int OrderLineNo, string? ItemCode, string Description, decimal Quantity, decimal UnitPrice);

public sealed record DeliveryDto(
    Guid Id, string Number, Guid OrderId, string OrderNumber, DateOnly Date, string? WarehouseCode, string? Notes, string? StockDocumentNumber,
    DateTimeOffset? PostedAt, string? PostingError, ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks,
    string CreatedBy, DateTimeOffset CreatedAt, IReadOnlyList<DeliveryLineDto> Lines);

public sealed record InvoiceLineRequest(int LineNo, decimal Quantity);

public sealed record CreateSalesInvoiceRequest(Guid OrderId, DateOnly InvoiceDate, IReadOnlyList<InvoiceLineRequest> Lines);

public sealed record SalesInvoiceLineDto(int OrderLineNo, decimal Quantity, decimal UnitPrice);

public sealed record SalesInvoiceDto(
    Guid Id, string Number, Guid OrderId, string OrderNumber, string CustomerCode, DateOnly InvoiceDate,
    Guid ArInvoiceId, string ArInvoiceNumber, decimal GrossTotal, string CreatedBy, DateTimeOffset CreatedAt, IReadOnlyList<SalesInvoiceLineDto> Lines);

/// <param name="ToStock">False: cannot be sold again.</param>
public sealed record ReturnLineRequest(int LineNo, decimal Quantity, bool ToStock);

/// <param name="InvoiceId">The sales invoice to credit; null when it was not invoiced yet.</param>
public sealed record CreateSalesReturnRequest(Guid DeliveryId, Guid? InvoiceId, DateOnly Date, string Reason, IReadOnlyList<ReturnLineRequest> Lines);

public sealed record SalesReturnLineDto(int OrderLineNo, string? ItemCode, string Description, decimal Quantity, decimal UnitPrice, bool ToStock);

public sealed record SalesReturnDto(
    Guid Id, string Number, Guid OrderId, string OrderNumber, string CustomerCode, Guid DeliveryId, string DeliveryNumber, Guid? InvoiceId, string? InvoiceNumber,
    DateOnly Date, string Reason, Guid? CreditNoteId, string? CreditNoteNumber, string? StockDocumentNumber, DateTimeOffset? PostedAt, string? PostingError,
    ApprovalStatus Status, string? VerifiedBy, DateTimeOffset? VerifiedAt, string? VerifierRemarks, string CreatedBy, DateTimeOffset CreatedAt,
    IReadOnlyList<SalesReturnLineDto> Lines);

internal static class SalesMappings
{
    public static SalesReturnDto ToDto(this SalesReturn r) => new(
        r.Id, r.Number, r.OrderId, r.OrderNumber, r.CustomerCode, r.DeliveryId, r.DeliveryNumber, r.InvoiceId, r.InvoiceNumber,
        r.Date, r.Reason, r.CreditNoteId, r.CreditNoteNumber, r.StockDocumentNumber, r.PostedAt, r.PostingError,
        r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CreatedBy, r.CreatedAt,
        r.Lines.OrderBy(l => l.OrderLineNo).Select(l => new SalesReturnLineDto(l.OrderLineNo, l.ItemCode, l.Description, l.Quantity, l.UnitPrice, l.ToStock)).ToList());

    public static OrderCreditDto ToDto(this CustomerStanding s) => new(
        s.Limit, s.Owes, s.OtherOrders, s.ThisOrder, s.WouldOwe, s.Overdue, s.DaysLate, s.DaysAllowed, s.OverLimit, s.TooLate, s.IsGood ? null : s.Reason);

    public static OrderStockDto ToDto(this OrderStock s) => new(s.ItemCode, s.Needed, s.OnHand, s.Reserved, s.Free, s.Missing);

    public static SalesOrderDto ToDto(this SalesOrder o) => new(
        o.Id, o.Number, o.CustomerCode, o.CustomerName, o.CurrencyCode, o.OrderDate, o.ExpectedDate, o.WarehouseCode, o.Reference, o.Notes, o.QuoteId, o.QuoteNumber, o.State, o.NetTotal,
        o.Status, o.VerifiedBy, o.VerifiedAt, o.VerifierRemarks, o.CreatedBy, o.CreatedAt, o.Maker, o.ChangedAt,
        o.Lines.OrderBy(l => l.LineNo).Select(l => new SalesOrderLineDto(
            l.LineNo, l.ItemCode, l.IncomeAccountCode, l.Description, l.Quantity, l.BasePrice, l.DiscountPercent, l.UnitPrice, l.AgreedPrice, l.TaxCode, l.Net, l.Delivered, l.Invoiced, l.Returned, l.OfferCode, l.OfferName)).ToList(),
        o.CreditException);

    public static DeliveryDto ToDto(this Delivery r) => new(
        r.Id, r.Number, r.OrderId, r.OrderNumber, r.Date, r.WarehouseCode, r.Notes, r.StockDocumentNumber, r.PostedAt, r.PostingError,
        r.Status, r.VerifiedBy, r.VerifiedAt, r.VerifierRemarks, r.CreatedBy, r.CreatedAt,
        r.Lines.OrderBy(l => l.OrderLineNo).Select(l => new DeliveryLineDto(l.OrderLineNo, l.ItemCode, l.Description, l.Quantity, l.UnitPrice)).ToList());

    public static SalesInvoiceDto ToDto(this SalesInvoice i) => new(
        i.Id, i.Number, i.OrderId, i.OrderNumber, i.CustomerCode, i.InvoiceDate, i.ArInvoiceId, i.ArInvoiceNumber, i.GrossTotal,
        i.CreatedBy, i.CreatedAt, i.Lines.OrderBy(l => l.OrderLineNo).Select(l => new SalesInvoiceLineDto(l.OrderLineNo, l.Quantity, l.UnitPrice)).ToList());
}
