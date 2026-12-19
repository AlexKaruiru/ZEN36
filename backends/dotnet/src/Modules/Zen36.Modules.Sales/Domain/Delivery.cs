using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Domain;

/// <summary>
/// Goods (and services) delivered against an approved sales order (approval per policy "sales.delivery").
/// When approved, stock lines go to Inventory as a stock issue at cost (Dr cost of sales, Cr inventory) through
/// Inventory.Contracts; service lines only count as delivered, so they can be invoiced. One open delivery per order.
/// If inventory refuses (e.g. the ledger period is closed), the reason is kept and POST /post retries.
/// </summary>
public sealed class Delivery : ApprovableEntity
{
    public const string RecordType = "sales.delivery";

    public const int PostingErrorMaxLength = 500;

    private readonly List<DeliveryLine> _lines = [];

    private Delivery() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    public string? WarehouseCode { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Inventory delivery number (SR-...), when the delivery had stock lines.</summary>
    public string? StockDocumentNumber { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostingError { get; private set; }

    public IReadOnlyList<DeliveryLine> Lines => _lines;

    public bool IsPosted => PostedAt is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public bool IsOpen => Status != ApprovalStatus.Rejected && !IsPosted;

    public bool HasStock => _lines.Any(l => l.ItemCode is not null);

    public string SourceKey => $"sales:dn:{Id:N}";

    public static Result<Delivery> Create(string number, SalesOrder order, DateOnly date, string? notes, IReadOnlyList<(int LineNo, decimal Quantity)> lines)
    {
        if (lines.Count is 0 or > SalesOrder.MaxLines || lines.Select(l => l.LineNo).Distinct().Count() != lines.Count)
        {
            return SalesErrors.LinesRequired;
        }

        if (notes?.Trim().Length > 500)
        {
            return SalesErrors.ReferenceTooLong;
        }

        if (date < order.OrderDate)
        {
            return SalesErrors.DatesInvalid;
        }

        var fits = order.CanDeliver(lines);
        if (fits.IsFailure)
        {
            return fits.Error;
        }

        var delivery = new Delivery
        {
            Number = number,
            OrderId = order.Id,
            OrderNumber = order.Number,
            Date = date,
            WarehouseCode = order.WarehouseCode,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        foreach (var (lineNo, quantity) in lines)
        {
            var line = order.Line(lineNo).Value;
            if (decimal.Round(quantity, 4) != quantity)
            {
                return SalesErrors.LineInvalid(lineNo);
            }

            delivery._lines.Add(new DeliveryLine(delivery.Id, line, quantity));
        }

        return delivery;
    }

    public IReadOnlyList<(int LineNo, decimal Quantity)> Quantities() => _lines.Select(l => (l.OrderLineNo, l.Quantity)).ToList();

    public void MarkPosted(string? stockDocumentNumber, DateTimeOffset now)
    {
        StockDocumentNumber = stockDocumentNumber;
        PostedAt = now;
        PostingError = null;
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;
}

public sealed class DeliveryLine : Entity
{
    private DeliveryLine() { } // EF Core

    internal DeliveryLine(Guid deliveryId, SalesOrderLine line, decimal quantity)
    {
        DeliveryId = deliveryId;
        OrderLineNo = line.LineNo;
        ItemCode = line.ItemCode;
        Description = line.Description;
        Quantity = quantity;
        UnitPrice = line.UnitPrice;
    }

    public Guid DeliveryId { get; private set; }

    public int OrderLineNo { get; private set; }

    public string? ItemCode { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    /// <summary>The order price (customer currency), for reference; stock leaves at inventory cost.</summary>
    public decimal UnitPrice { get; private set; }
}

/// <summary>
/// Bills what was delivered and not yet invoiced, at the order price. Not approved here: it becomes an AR invoice
/// through Ledger.Contracts (reference = this number), and finance approves that ("fin.ar_invoice").
/// </summary>
public sealed class SalesInvoice : AuditableEntity
{
    private readonly List<SalesInvoiceLine> _lines = [];

    private SalesInvoice() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public string CustomerCode { get; private set; } = string.Empty;

    public DateOnly InvoiceDate { get; private set; }

    public Guid ArInvoiceId { get; private set; }

    public string ArInvoiceNumber { get; private set; } = string.Empty;

    public decimal GrossTotal { get; private set; }

    public IReadOnlyList<SalesInvoiceLine> Lines => _lines;

    public static Result<SalesInvoice> Create(string number, SalesOrder order, DateOnly invoiceDate, IReadOnlyList<(int LineNo, decimal Quantity)> quantities)
    {
        var lines = quantities.Select(q => (q.LineNo, q.Quantity, order.Line(q.LineNo) is { IsSuccess: true } l ? l.Value.UnitPrice : 0m)).ToList();
        if (lines.Count is 0 or > SalesOrder.MaxLines || lines.Select(l => l.LineNo).Distinct().Count() != lines.Count)
        {
            return SalesErrors.LinesRequired;
        }

        var fits = order.CanInvoice(lines);
        if (fits.IsFailure)
        {
            return fits.Error;
        }

        var invoice = new SalesInvoice
        {
            Number = number,
            OrderId = order.Id,
            OrderNumber = order.Number,
            CustomerCode = order.CustomerCode,
            InvoiceDate = invoiceDate,
        };
        foreach (var (lineNo, quantity, unitPrice) in lines)
        {
            invoice._lines.Add(new SalesInvoiceLine(invoice.Id, order.Line(lineNo).Value, quantity, unitPrice));
        }

        return invoice;
    }

    /// <summary>AR invoice lines: (description, income account, quantity, unit price, tax code).</summary>
    public IReadOnlyList<(string Description, string Account, decimal Quantity, decimal UnitPrice, string? TaxCode)> ArLines(SalesOrder order) =>
        _lines.Select(l =>
        {
            var line = order.Line(l.OrderLineNo).Value;
            return ($"{order.Number}/{line.LineNo} {line.Description}", line.IncomeAccountCode, l.Quantity, l.UnitPrice, line.TaxCode);
        }).ToList();

    public IReadOnlyList<(int LineNo, decimal Quantity, decimal UnitPrice)> Quantities() => _lines.Select(l => (l.OrderLineNo, l.Quantity, l.UnitPrice)).ToList();

    public void LinkArInvoice(Guid arInvoiceId, string arInvoiceNumber, decimal grossTotal)
    {
        ArInvoiceId = arInvoiceId;
        ArInvoiceNumber = arInvoiceNumber;
        GrossTotal = grossTotal;
    }
}

public sealed class SalesInvoiceLine : Entity
{
    private SalesInvoiceLine() { } // EF Core

    internal SalesInvoiceLine(Guid invoiceId, SalesOrderLine line, decimal quantity, decimal unitPrice)
    {
        InvoiceId = invoiceId;
        OrderLineNo = line.LineNo;
        Quantity = quantity;
        UnitPrice = unitPrice;
    }

    public Guid InvoiceId { get; private set; }

    public int OrderLineNo { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }
}
