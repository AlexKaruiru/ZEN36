using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Domain;

public enum OrderState
{
    Open,

    /// <summary>Fully invoiced, or short-closed by a user: nothing more is delivered or invoiced.</summary>
    Closed,

    /// <summary>Cancelled before anything was delivered.</summary>
    Cancelled,
}

/// <param name="ItemCode">Stock line (issued from inventory on delivery); null for a service line.</param>
/// <param name="IncomeAccountCode">Income account credited when invoiced (every line).</param>
public sealed record OrderLineInput(string? ItemCode, string IncomeAccountCode, string Description, decimal Quantity, decimal UnitPrice, string? TaxCode);

/// <summary>
/// A sales order (approval per policy "sales.sales_order"). No journal: stock leaves at cost on delivery (Dr cost of
/// sales, Cr inventory) and revenue is booked when the delivered quantity is invoiced (an AR invoice). Prices are in
/// the customer's currency, net of tax.
/// </summary>
public sealed class SalesOrder : ApprovableEntity
{
    public const string RecordType = "sales.sales_order";

    public const int MaxLines = 200;

    private readonly List<SalesOrderLine> _lines = [];

    private SalesOrder() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public string CustomerCode { get; private set; } = string.Empty;

    public string CustomerName { get; private set; } = string.Empty;

    public string CurrencyCode { get; private set; } = string.Empty;

    public DateOnly OrderDate { get; private set; }

    public DateOnly? ExpectedDate { get; private set; }

    public string? WarehouseCode { get; private set; }

    public string? Reference { get; private set; }

    public string? Notes { get; private set; }

    public OrderState State { get; private set; } = OrderState.Open;

    public decimal NetTotal { get; private set; }

    public IReadOnlyList<SalesOrderLine> Lines => _lines;

    public bool IsOpen => Status == ApprovalStatus.Approved && State == OrderState.Open;

    public static Result<SalesOrder> Create(
        string number, string customerCode, string customerName, string currencyCode, DateOnly orderDate, DateOnly? expectedDate,
        string? warehouseCode, string? reference, string? notes, IReadOnlyList<OrderLineInput> lines, int decimals)
    {
        if (lines.Count is 0 or > MaxLines)
        {
            return SalesErrors.LinesRequired;
        }

        if (expectedDate < orderDate)
        {
            return SalesErrors.DatesInvalid;
        }

        if (reference?.Trim().Length > 50 || notes?.Trim().Length > 500)
        {
            return SalesErrors.ReferenceTooLong;
        }

        var warehouse = string.IsNullOrWhiteSpace(warehouseCode) ? null : warehouseCode.Trim().ToUpperInvariant();
        if (lines.Any(l => !string.IsNullOrWhiteSpace(l.ItemCode)) && warehouse is null)
        {
            return SalesErrors.WarehouseRequired;
        }

        var order = new SalesOrder
        {
            Number = number,
            CustomerCode = customerCode,
            CustomerName = customerName,
            CurrencyCode = currencyCode,
            OrderDate = orderDate,
            ExpectedDate = expectedDate,
            WarehouseCode = warehouse,
            Reference = Clean(reference),
            Notes = Clean(notes),
        };

        for (var i = 0; i < lines.Count; i++)
        {
            var line = SalesOrderLine.Create(order.Id, i + 1, lines[i], decimals);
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
    public Result Correct(SalesOrder copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        CustomerCode = copy.CustomerCode;
        CustomerName = copy.CustomerName;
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

    public Result<SalesOrderLine> Line(int lineNo) =>
        _lines.FirstOrDefault(l => l.LineNo == lineNo) is { } line ? line : SalesErrors.OrderLineNotFound(Number, lineNo);

    /// <summary>Checks a delivery fits (open order, existing lines, not more than ordered and not yet delivered).</summary>
    public Result CanDeliver(IEnumerable<(int LineNo, decimal Quantity)> lines)
    {
        if (!IsOpen)
        {
            return SalesErrors.OrderNotOpen(Number);
        }

        foreach (var (lineNo, quantity) in lines)
        {
            var line = Line(lineNo);
            if (line.IsFailure)
            {
                return line.Error;
            }

            if (quantity <= 0 || quantity > line.Value.ToDeliver)
            {
                return SalesErrors.OverDelivery(Number, lineNo, line.Value.ToDeliver);
            }
        }

        return Result.Success();
    }

    public Result Deliver(IReadOnlyList<(int LineNo, decimal Quantity)> lines)
    {
        var check = CanDeliver(lines);
        if (check.IsFailure)
        {
            return check;
        }

        foreach (var (lineNo, quantity) in lines)
        {
            Line(lineNo).Value.AddDelivered(quantity);
        }

        return Result.Success();
    }

    /// <summary>Invoiced quantity never above delivered; the price is always the order price.</summary>
    public Result CanInvoice(IEnumerable<(int LineNo, decimal Quantity, decimal UnitPrice)> lines)
    {
        if (Status != ApprovalStatus.Approved || State == OrderState.Cancelled) // closed early: what was delivered is still invoiced
        {
            return SalesErrors.OrderNotOpen(Number);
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
                return SalesErrors.OverInvoice(Number, lineNo, line.Value.ToInvoice);
            }

            if (unitPrice != line.Value.UnitPrice)
            {
                return SalesErrors.PriceMismatch(Number, lineNo, line.Value.UnitPrice);
            }
        }

        return Result.Success();
    }

    /// <summary>Records an invoice; the order closes itself once every line is fully invoiced or returned.</summary>
    public Result Invoice(IReadOnlyList<(int LineNo, decimal Quantity, decimal UnitPrice)> lines)
    {
        var check = CanInvoice(lines);
        if (check.IsFailure)
        {
            return check;
        }

        foreach (var (lineNo, quantity, _) in lines)
        {
            Line(lineNo).Value.AddInvoiced(quantity);
        }

        CloseWhenDone();
        return Result.Success();
    }

    /// <summary>Goods that came back before they were invoiced (checked by the return).</summary>
    public void TakeBack(IEnumerable<(int LineNo, decimal Quantity)> lines)
    {
        foreach (var (lineNo, quantity) in lines)
        {
            Line(lineNo).Value.AddReturned(quantity);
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

    /// <summary>Short-close: what was not delivered is no longer expected.</summary>
    public Result Close()
    {
        if (!IsOpen)
        {
            return SalesErrors.OrderNotOpen(Number);
        }

        State = OrderState.Closed;
        return Result.Success();
    }

    public Result Cancel()
    {
        if (!IsOpen)
        {
            return SalesErrors.OrderNotOpen(Number);
        }

        if (_lines.Any(l => l.Delivered > 0))
        {
            return SalesErrors.OrderHasDeliveries(Number);
        }

        State = OrderState.Cancelled;
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class SalesOrderLine : Entity
{
    private SalesOrderLine() { } // EF Core

    public Guid OrderId { get; private set; }

    public int LineNo { get; private set; }

    public string? ItemCode { get; private set; }

    public string IncomeAccountCode { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public string? TaxCode { get; private set; }

    public decimal Net { get; private set; }

    public decimal Delivered { get; private set; }

    public decimal Invoiced { get; private set; }

    public bool IsStock => ItemCode is not null;

    public decimal ToDeliver => Quantity - Delivered;

    /// <summary>Came back before it was invoiced, so it never will be.</summary>
    public decimal Returned { get; private set; }

    public decimal ToInvoice => Delivered - Returned - Invoiced;

    public bool IsDone => Invoiced + Returned == Quantity;

    internal void MoveTo(Guid orderId) => OrderId = orderId;

    internal static Result<SalesOrderLine> Create(Guid orderId, int lineNo, OrderLineInput input, int decimals)
    {
        var item = string.IsNullOrWhiteSpace(input.ItemCode) ? null : input.ItemCode.Trim().ToUpperInvariant();
        var account = string.IsNullOrWhiteSpace(input.IncomeAccountCode) ? null : input.IncomeAccountCode.Trim();
        if (account is null || item?.Length > 30 || account?.Length > 20
            || string.IsNullOrWhiteSpace(input.Description) || input.Description.Trim().Length > 200
            || input.Quantity <= 0 || decimal.Round(input.Quantity, 4) != input.Quantity
            || input.UnitPrice < 0 || decimal.Round(input.UnitPrice, 6) != input.UnitPrice
            || input.TaxCode?.Trim().Length > 20)
        {
            return SalesErrors.LineInvalid(lineNo);
        }

        return new SalesOrderLine
        {
            OrderId = orderId,
            LineNo = lineNo,
            ItemCode = item,
            IncomeAccountCode = account!,
            Description = input.Description.Trim(),
            Quantity = input.Quantity,
            UnitPrice = input.UnitPrice,
            TaxCode = string.IsNullOrWhiteSpace(input.TaxCode) ? null : input.TaxCode.Trim().ToUpperInvariant(),
            Net = decimal.Round(input.Quantity * input.UnitPrice, decimals, MidpointRounding.AwayFromZero),
        };
    }

    internal void AddDelivered(decimal quantity) => Delivered += quantity;

    internal void AddInvoiced(decimal quantity) => Invoiced += quantity;

    internal void AddReturned(decimal quantity) => Returned += quantity;
}
