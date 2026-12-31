using Zen36.Modules.Inventory.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Domain;

/// <summary>
/// Goods (and services) received against an approved purchase order (approval per policy "proc.goods_receipt").
/// When approved, stock lines go to Inventory as a receipt (Dr inventory, Cr goods-received-not-invoiced) through
/// Inventory.Contracts; service lines only count as received, for the 3-way match. One open receipt per order.
/// If inventory refuses (e.g. the ledger period is closed), the reason is kept and POST /post retries.
/// </summary>
public sealed class GoodsReceipt : ApprovableEntity
{
    public const string RecordType = "proc.goods_receipt";

    public const int PostingErrorMaxLength = 500;

    private readonly List<GoodsReceiptLine> _lines = [];

    private GoodsReceipt() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    public string? WarehouseCode { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>The file they came with (<see cref="Shipment"/>), for goods from abroad.</summary>
    public Guid? ShipmentId { get; private set; }

    public string? ShipmentNumber { get; private set; }

    /// <summary>Inventory receipt number (SR-...), when the receipt had stock lines.</summary>
    public string? StockDocumentNumber { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostingError { get; private set; }

    /// <summary>Base units per 1 unit of the order's currency on the day of the receipt; null for the base currency, or not posted yet.</summary>
    public decimal? ExchangeRate { get; private set; }

    public DateOnly? RateDate { get; private set; }

    public IReadOnlyList<GoodsReceiptLine> Lines => _lines;

    public bool IsPosted => PostedAt is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public bool IsOpen => Status != ApprovalStatus.Rejected && !IsPosted;

    public bool HasStock => _lines.Any(l => l.ItemCode is not null);

    public string SourceKey => $"proc:grn:{Id:N}";

    public static Result<GoodsReceipt> Create(string number, PurchaseOrder order, DateOnly date, string? notes, IReadOnlyList<(int LineNo, decimal Quantity, IReadOnlyList<ReceivedBatch> Batches)> lines)
    {
        if (lines.Count is 0 or > PurchaseOrder.MaxLines || lines.Select(l => l.LineNo).Distinct().Count() != lines.Count)
        {
            return ProcErrors.LinesRequired;
        }

        if (notes?.Trim().Length > 500)
        {
            return ProcErrors.ReferenceTooLong;
        }

        if (date < order.OrderDate)
        {
            return ProcErrors.DatesInvalid;
        }

        var fits = order.CanReceive(lines.Select(l => (l.LineNo, l.Quantity)).ToList());
        if (fits.IsFailure)
        {
            return fits.Error;
        }

        var receipt = new GoodsReceipt
        {
            Number = number,
            OrderId = order.Id,
            OrderNumber = order.Number,
            Date = date,
            WarehouseCode = order.WarehouseCode,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };

        foreach (var (lineNo, quantity, batches) in lines)
        {
            var line = order.Line(lineNo).Value;
            if (decimal.Round(quantity, 4) != quantity)
            {
                return ProcErrors.LineInvalid(lineNo);
            }

            if (batches.Count > 0 && line.ItemCode is null)
            {
                return ProcErrors.LineInvalid(lineNo); // a service has no batches
            }

            receipt._lines.Add(new GoodsReceiptLine(receipt.Id, line, quantity, batches));
        }

        return receipt;
    }

    public Result ComesWith(Shipment shipment, PurchaseOrder order)
    {
        var fits = shipment.CanReceive(order);
        if (fits.IsSuccess)
        {
            (ShipmentId, ShipmentNumber) = (shipment.Id, shipment.Number);
        }

        return fits;
    }

    public IReadOnlyList<(int LineNo, decimal Quantity)> Quantities() => _lines.Select(l => (l.OrderLineNo, l.Quantity)).ToList();

    /// <summary>Before posting; the day's rate may have been corrected since an attempt that was refused.</summary>
    public void SetRate(decimal rate, DateOnly? rateDate) => (ExchangeRate, RateDate) = (rate, rateDate);

    /// <summary>What one unit costs in stock, in the base currency.</summary>
    public decimal UnitCost(GoodsReceiptLine line) => decimal.Round(line.UnitPrice * (ExchangeRate ?? 1m), 6, MidpointRounding.AwayFromZero);

    /// <summary>What <paramref name="quantity"/> of an order line was booked at in stock, in the base currency; null: not a foreign order, or not stock.</summary>
    public decimal? ForeignValue(int orderLineNo, decimal quantity, int decimals) =>
        ExchangeRate is not null && _lines.FirstOrDefault(l => l.OrderLineNo == orderLineNo) is { ItemCode: not null } line
            ? decimal.Round(quantity * UnitCost(line), decimals, MidpointRounding.AwayFromZero)
            : null;

    public void MarkPosted(string? stockDocumentNumber, DateTimeOffset now)
    {
        StockDocumentNumber = stockDocumentNumber;
        PostedAt = now;
        PostingError = null;
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;
}

public sealed class GoodsReceiptLine : Entity
{
    private readonly List<GoodsReceiptBatch> _batches = [];

    private GoodsReceiptLine() { } // EF Core

    internal GoodsReceiptLine(Guid receiptId, PurchaseOrderLine line, decimal quantity, IReadOnlyList<ReceivedBatch> batches)
    {
        ReceiptId = receiptId;
        OrderLineNo = line.LineNo;
        ItemCode = line.ItemCode;
        Description = line.Description;
        Quantity = quantity;
        UnitPrice = line.UnitPrice;
        _batches.AddRange(batches.Select(b => new GoodsReceiptBatch(Id, b)));
    }

    public Guid ReceiptId { get; private set; }

    public int OrderLineNo { get; private set; }

    public string? ItemCode { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    /// <summary>The order price, in the currency of the order; stock is valued at <see cref="GoodsReceipt.UnitCost"/>.</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>For items kept in batches; Inventory checks them.</summary>
    public IReadOnlyList<GoodsReceiptBatch> Batches => _batches;
}

public sealed class GoodsReceiptBatch : Entity
{
    private GoodsReceiptBatch() { } // EF Core

    internal GoodsReceiptBatch(Guid lineId, ReceivedBatch batch) =>
        (LineId, Code, ExpiryDate, Quantity) = (lineId, batch.Code.Trim().ToUpperInvariant(), batch.ExpiryDate, batch.Quantity);

    public Guid LineId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public DateOnly? ExpiryDate { get; private set; }

    public decimal Quantity { get; private set; }
}

/// <summary>
/// A supplier invoice matched to a purchase order (3-way: ordered, received, invoiced). Not approved here: it becomes
/// an AP bill through Ledger.Contracts, and finance approves the bill ("fin.ap_bill"). Stock lines debit
/// goods-received-not-invoiced (clearing what the receipt credited); service lines debit their expense account.
/// </summary>
public sealed class SupplierInvoice : AuditableEntity
{
    private readonly List<SupplierInvoiceLine> _lines = [];

    private SupplierInvoice() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public string SupplierCode { get; private set; } = string.Empty;

    public string SupplierInvoiceNumber { get; private set; } = string.Empty;

    public DateOnly InvoiceDate { get; private set; }

    public Guid BillId { get; private set; }

    public string BillNumber { get; private set; } = string.Empty;

    public decimal GrossTotal { get; private set; }

    public IReadOnlyList<SupplierInvoiceLine> Lines => _lines;

    public static Result<SupplierInvoice> Create(
        string number, PurchaseOrder order, string supplierInvoiceNumber, DateOnly invoiceDate, IReadOnlyList<(int LineNo, decimal Quantity, decimal UnitPrice)> lines)
    {
        if (string.IsNullOrWhiteSpace(supplierInvoiceNumber) || supplierInvoiceNumber.Trim().Length > 50)
        {
            return ProcErrors.SupplierInvoiceNumberRequired;
        }

        if (lines.Count is 0 or > PurchaseOrder.MaxLines || lines.Select(l => l.LineNo).Distinct().Count() != lines.Count)
        {
            return ProcErrors.LinesRequired;
        }

        var fits = order.CanInvoice(lines);
        if (fits.IsFailure)
        {
            return fits.Error;
        }

        var invoice = new SupplierInvoice
        {
            Number = number,
            OrderId = order.Id,
            OrderNumber = order.Number,
            SupplierCode = order.SupplierCode,
            SupplierInvoiceNumber = supplierInvoiceNumber.Trim(),
            InvoiceDate = invoiceDate,
        };
        foreach (var (lineNo, quantity, unitPrice) in lines)
        {
            invoice._lines.Add(new SupplierInvoiceLine(invoice.Id, order.Line(lineNo).Value, quantity, unitPrice));
        }

        return invoice;
    }

    /// <summary>AP bill lines. The base net is only for stock in a foreign currency: what its receipts were booked at. Before the order counts the invoice.</summary>
    public IReadOnlyList<(string Description, string Account, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal? BaseNet)> BillLines(
        PurchaseOrder order, string grniAccount, bool foreign, int decimals) =>
        _lines.Select(l =>
        {
            var line = order.Line(l.OrderLineNo).Value;
            return ($"{order.Number}/{line.LineNo} {line.Description}", line.IsStock ? grniAccount : line.ExpenseAccountCode!, l.Quantity, l.UnitPrice, line.TaxCode,
                foreign && line.IsStock ? line.ValueOf(l.Quantity, decimals) : (decimal?)null);
        }).ToList();

    public IReadOnlyList<(int LineNo, decimal Quantity, decimal UnitPrice)> Quantities() => _lines.Select(l => (l.OrderLineNo, l.Quantity, l.UnitPrice)).ToList();

    public void LinkBill(Guid billId, string billNumber, decimal grossTotal)
    {
        BillId = billId;
        BillNumber = billNumber;
        GrossTotal = grossTotal;
    }
}

public sealed class SupplierInvoiceLine : Entity
{
    private SupplierInvoiceLine() { } // EF Core

    internal SupplierInvoiceLine(Guid invoiceId, PurchaseOrderLine line, decimal quantity, decimal unitPrice)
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
