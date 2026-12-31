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

    /// <summary>The quote it was made from.</summary>
    public Guid? QuoteId { get; private set; }

    public string? QuoteNumber { get; private set; }

    public OrderState State { get; private set; } = OrderState.Open;

    /// <summary>What was wrong with the customer's credit when someone approved the order all the same; null: nothing, or not checked.</summary>
    public string? CreditException { get; private set; }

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

    public Result MadeFrom(SalesQuote quote, DateOnly today)
    {
        var ordered = quote.Order(this, today);
        if (ordered.IsSuccess)
        {
            (QuoteId, QuoteNumber) = (quote.Id, quote.Number);
        }

        return ordered;
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(SalesOrder copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        if (QuoteNumber is not null && (copy.CustomerCode != CustomerCode || copy.CurrencyCode != CurrencyCode))
        {
            return SalesErrors.QuoteForOther(QuoteNumber, CustomerCode, CurrencyCode);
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

    /// <summary>The approver saw that the customer owes too much or pays too late, and lets the order go on.</summary>
    public void AllowCredit(CustomerStanding standing) => CreditException = standing.Reason;

    /// <summary>What still has to be invoiced, tax included. A tax code that is no longer in use counts as no tax.</summary>
    /// <param name="rates">Percent by tax code.</param>
    public decimal Unbilled(IReadOnlyDictionary<string, decimal> rates, int decimals) => _lines.Sum(l =>
    {
        var quantity = State switch { OrderState.Open => l.Quantity - l.Returned - l.Invoiced, OrderState.Closed => l.ToInvoice, _ => 0 };
        var rate = l.TaxCode is not null && rates.TryGetValue(l.TaxCode, out var r) ? r : 0;
        return decimal.Round(quantity * l.UnitPrice * (1 + (rate / 100)), decimals, MidpointRounding.AwayFromZero);
    });

    /// <summary>Was it approved after that other order (or is it not approved yet)? Who is first gets the stock.</summary>
    public bool ComesAfter(DateTimeOffset otherApprovedAt, string otherNumber) =>
        Status != ApprovalStatus.Approved || VerifiedAt is not { } mine || mine > otherApprovedAt || (mine == otherApprovedAt && string.CompareOrdinal(Number, otherNumber) > 0);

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

    /// <summary>Before the discount.</summary>
    public decimal BasePrice { get; private set; }

    public decimal DiscountPercent { get; private set; }

    /// <summary>What is paid for one: the price less the discount and the offer.</summary>
    public decimal UnitPrice { get; private set; }

    /// <summary>What the customer pays by price list and terms on the day of the order, for the approver to compare; null: no price is kept for it.</summary>
    public decimal? AgreedPrice { get; private set; }

    /// <summary>The offer in the unit price; the name as the customer read it that day.</summary>
    public string? OfferCode { get; private set; }

    public string? OfferName { get; private set; }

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
        var line = LinePrice.Check(input, lineNo, decimals);
        if (line.IsFailure)
        {
            return line.Error;
        }

        var l = line.Value;
        return new SalesOrderLine
        {
            OrderId = orderId, LineNo = lineNo, ItemCode = l.ItemCode, IncomeAccountCode = l.IncomeAccountCode, Description = l.Description, Quantity = l.Quantity,
            BasePrice = l.BasePrice, DiscountPercent = l.DiscountPercent, UnitPrice = l.UnitPrice, AgreedPrice = l.AgreedPrice, TaxCode = l.TaxCode, Net = l.Net,
            OfferCode = l.OfferCode, OfferName = l.OfferName,
        };
    }

    internal void AddDelivered(decimal quantity) => Delivered += quantity;

    internal void AddInvoiced(decimal quantity) => Invoiced += quantity;

    internal void AddReturned(decimal quantity) => Returned += quantity;
}
