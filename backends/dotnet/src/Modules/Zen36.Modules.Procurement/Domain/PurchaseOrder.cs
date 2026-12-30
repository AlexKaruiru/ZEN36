using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Domain;

public enum OrderState
{
    Open,

    /// <summary>Fully invoiced, or short-closed by a user: nothing more is received; what was received can still be invoiced.</summary>
    Closed,

    /// <summary>Cancelled before anything was received.</summary>
    Cancelled,
}

/// <param name="ItemCode">Stock line (received into inventory); null for a service/expense line.</param>
/// <param name="ExpenseAccountCode">Service/expense line; null for a stock line.</param>
public sealed record OrderLineInput(string? ItemCode, string? ExpenseAccountCode, string Description, decimal Quantity, decimal UnitPrice, string? TaxCode);

/// <summary>
/// A purchase order (approval per policy "proc.purchase_order"). No journal: money moves only when goods are received
/// (stock lines, into inventory) and when the supplier invoice is matched (into AP). Prices are in the supplier's
/// currency, net of tax.
/// </summary>
public sealed class PurchaseOrder : ApprovableEntity
{
    public const string RecordType = "proc.purchase_order";

    public const int MaxLines = 200;

    private readonly List<PurchaseOrderLine> _lines = [];

    private PurchaseOrder() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string SupplierCode { get; private set; } = string.Empty;

    public string SupplierName { get; private set; } = string.Empty;

    public string CurrencyCode { get; private set; } = string.Empty;

    public DateOnly OrderDate { get; private set; }

    public DateOnly? ExpectedDate { get; private set; }

    public string? WarehouseCode { get; private set; }

    public string? Reference { get; private set; }

    public string? Notes { get; private set; }

    public OrderState State { get; private set; } = OrderState.Open;

    public decimal NetTotal { get; private set; }

    public IReadOnlyList<PurchaseOrderLine> Lines => _lines;

    public bool IsOpen => Status == ApprovalStatus.Approved && State == OrderState.Open;

    public static Result<PurchaseOrder> Create(
        string number, string supplierCode, string supplierName, string currencyCode, DateOnly orderDate, DateOnly? expectedDate,
        string? warehouseCode, string? reference, string? notes, IReadOnlyList<OrderLineInput> lines, int decimals)
    {
        if (lines.Count is 0 or > MaxLines)
        {
            return ProcErrors.LinesRequired;
        }

        if (expectedDate < orderDate)
        {
            return ProcErrors.DatesInvalid;
        }

        if (reference?.Trim().Length > 50 || notes?.Trim().Length > 500)
        {
            return ProcErrors.ReferenceTooLong;
        }

        var warehouse = string.IsNullOrWhiteSpace(warehouseCode) ? null : warehouseCode.Trim().ToUpperInvariant();
        if (lines.Any(l => !string.IsNullOrWhiteSpace(l.ItemCode)) && warehouse is null)
        {
            return ProcErrors.WarehouseRequired;
        }

        var order = new PurchaseOrder
        {
            Number = number,
            SupplierCode = supplierCode,
            SupplierName = supplierName,
            CurrencyCode = currencyCode,
            OrderDate = orderDate,
            ExpectedDate = expectedDate,
            WarehouseCode = warehouse,
            Reference = Clean(reference),
            Notes = Clean(notes),
        };

        for (var i = 0; i < lines.Count; i++)
        {
            var line = PurchaseOrderLine.Create(order.Id, i + 1, lines[i], decimals);
            if (line.IsFailure)
            {
                return line.Error;
            }

            order._lines.Add(line.Value);
        }

        order.NetTotal = order._lines.Sum(l => l.Net);
        return order;
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(PurchaseOrder copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        SupplierCode = copy.SupplierCode;
        SupplierName = copy.SupplierName;
        CurrencyCode = copy.CurrencyCode;
        OrderDate = copy.OrderDate;
        ExpectedDate = copy.ExpectedDate;
        WarehouseCode = copy.WarehouseCode;
        Reference = copy.Reference;
        Notes = copy.Notes;
        NetTotal = copy.NetTotal;
        _lines.Clear();
        foreach (var line in copy._lines)
        {
            line.MoveTo(Id);
            _lines.Add(line);
        }

        MarkEdited();
        return Result.Success();
    }

    public Result<PurchaseOrderLine> Line(int lineNo) =>
        _lines.FirstOrDefault(l => l.LineNo == lineNo) is { } line ? line : ProcErrors.OrderLineNotFound(Number, lineNo);

    /// <summary>Checks a receipt fits (open order, existing lines, not more than ordered and not yet received).</summary>
    public Result CanReceive(IEnumerable<(int LineNo, decimal Quantity)> lines)
    {
        if (!IsOpen)
        {
            return ProcErrors.OrderNotOpen(Number);
        }

        foreach (var (lineNo, quantity) in lines)
        {
            var line = Line(lineNo);
            if (line.IsFailure)
            {
                return line.Error;
            }

            if (quantity <= 0 || quantity > line.Value.ToReceive)
            {
                return ProcErrors.OverReceipt(Number, lineNo, line.Value.ToReceive);
            }
        }

        return Result.Success();
    }

    /// <param name="values">Foreign currency only: by line, what the goods were booked at in stock.</param>
    public Result Receive(IReadOnlyList<(int LineNo, decimal Quantity)> lines, IReadOnlyDictionary<int, decimal>? values = null)
    {
        var check = CanReceive(lines);
        if (check.IsFailure)
        {
            return check;
        }

        foreach (var (lineNo, quantity) in lines)
        {
            Line(lineNo).Value.AddReceived(quantity, values?.GetValueOrDefault(lineNo) ?? 0m);
        }

        return Result.Success();
    }

    /// <summary>3-way match: invoiced quantity never above received; price equal to the order price.</summary>
    public Result CanInvoice(IEnumerable<(int LineNo, decimal Quantity, decimal UnitPrice)> lines)
    {
        if (Status != ApprovalStatus.Approved || State == OrderState.Cancelled) // closed early: what was received is still invoiced
        {
            return ProcErrors.OrderNotOpen(Number);
        }

        foreach (var (lineNo, quantity, unitPrice) in lines)
        {
            var line = Line(lineNo);
            if (line.IsFailure)
            {
                return line.Error;
            }

            if (quantity <= 0 || quantity > line.Value.ToInvoice)
            {
                return ProcErrors.OverInvoice(Number, lineNo, line.Value.ToInvoice);
            }

            if (unitPrice != line.Value.UnitPrice)
            {
                return ProcErrors.PriceMismatch(Number, lineNo, line.Value.UnitPrice);
            }
        }

        return Result.Success();
    }

    /// <summary>Records an invoice; the order closes itself once every line is fully invoiced.</summary>
    public Result Invoice(IReadOnlyList<(int LineNo, decimal Quantity, decimal UnitPrice)> lines, int decimals)
    {
        var check = CanInvoice(lines);
        if (check.IsFailure)
        {
            return check;
        }

        foreach (var (lineNo, quantity, _) in lines)
        {
            Line(lineNo).Value.AddInvoiced(quantity, decimals);
        }

        CloseWhenDone();
        return Result.Success();
    }

    /// <summary>Goods that went back before they were invoiced (checked by the return).</summary>
    /// <param name="lines">The value is what left the stock, for foreign currency only.</param>
    public void SendBack(IEnumerable<(int LineNo, decimal Quantity, decimal Value)> lines)
    {
        foreach (var (lineNo, quantity, value) in lines)
        {
            Line(lineNo).Value.AddReturned(quantity, value);
        }

        CloseWhenDone();
    }

    private void CloseWhenDone()
    {
        if (State == OrderState.Open && _lines.All(l => l.IsDone))
        {
            State = OrderState.Closed;
        }
    }

    /// <summary>Short-close: what was not received is no longer expected.</summary>
    public Result Close()
    {
        if (!IsOpen)
        {
            return ProcErrors.OrderNotOpen(Number);
        }

        State = OrderState.Closed;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (!IsOpen)
        {
            return ProcErrors.OrderNotOpen(Number);
        }

        if (_lines.Any(l => l.Received > 0))
        {
            return ProcErrors.OrderHasReceipts(Number);
        }

        State = OrderState.Cancelled;
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class PurchaseOrderLine : Entity
{
    private PurchaseOrderLine() { } // EF Core

    public Guid OrderId { get; private set; }

    public int LineNo { get; private set; }

    public string? ItemCode { get; private set; }

    public string? ExpenseAccountCode { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public string? TaxCode { get; private set; }

    public decimal Net { get; private set; }

    public decimal Received { get; private set; }

    public decimal Invoiced { get; private set; }

    /// <summary>Went back before it was invoiced, so no invoice is expected for it.</summary>
    public decimal Returned { get; private set; }

    /// <summary>Foreign currency only: what goods received and not invoiced yet were booked at in stock, in the base currency. The bill clears exactly this.</summary>
    public decimal UnbilledValue { get; private set; }

    public bool IsStock => ItemCode is not null;

    public decimal ToReceive => Quantity - Received;

    public decimal ToInvoice => Received - Returned - Invoiced;

    public bool IsDone => Invoiced + Returned == Quantity;

    internal void MoveTo(Guid orderId) => OrderId = orderId;

    internal static Result<PurchaseOrderLine> Create(Guid orderId, int lineNo, OrderLineInput input, int decimals)
    {
        var item = string.IsNullOrWhiteSpace(input.ItemCode) ? null : input.ItemCode.Trim().ToUpperInvariant();
        var account = string.IsNullOrWhiteSpace(input.ExpenseAccountCode) ? null : input.ExpenseAccountCode.Trim();
        if ((item is null) == (account is null) || item?.Length > 30 || account?.Length > 20
            || string.IsNullOrWhiteSpace(input.Description) || input.Description.Trim().Length > 200
            || input.Quantity <= 0 || decimal.Round(input.Quantity, 4) != input.Quantity
            || input.UnitPrice < 0 || decimal.Round(input.UnitPrice, 6) != input.UnitPrice
            || input.TaxCode?.Trim().Length > 20)
        {
            return ProcErrors.LineInvalid(lineNo);
        }

        return new PurchaseOrderLine
        {
            OrderId = orderId,
            LineNo = lineNo,
            ItemCode = item,
            ExpenseAccountCode = account,
            Description = input.Description.Trim(),
            Quantity = input.Quantity,
            UnitPrice = input.UnitPrice,
            TaxCode = string.IsNullOrWhiteSpace(input.TaxCode) ? null : input.TaxCode.Trim().ToUpperInvariant(),
            Net = decimal.Round(input.Quantity * input.UnitPrice, decimals, MidpointRounding.AwayFromZero),
        };
    }

    /// <summary>The part of <see cref="UnbilledValue"/> that an invoice of <paramref name="quantity"/> clears; the last one clears all that is left.</summary>
    public decimal ValueOf(decimal quantity, int decimals) =>
        quantity >= ToInvoice ? UnbilledValue : decimal.Round(UnbilledValue * quantity / ToInvoice, decimals, MidpointRounding.AwayFromZero);

    internal void AddReceived(decimal quantity, decimal value)
    {
        Received += quantity;
        UnbilledValue += value;
    }

    internal void AddInvoiced(decimal quantity, int decimals)
    {
        UnbilledValue -= ValueOf(quantity, decimals);
        Invoiced += quantity;
    }

    internal void AddReturned(decimal quantity, decimal value)
    {
        Returned += quantity;
        UnbilledValue = Math.Max(0m, UnbilledValue - value);
    }
}
