using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Domain;

/// <param name="ToStock">False for goods that cannot be sold again: they are credited, but their cost stays spent.</param>
public sealed record ReturnLineInput(int LineNo, decimal Quantity, bool ToStock);

/// <summary>
/// Goods (or services) of one delivery taken back (approval per policy "sales.return"). What was invoiced is credited on that sales invoice
/// through a credit note, which finance approves; what was not invoiced yet is no longer invoiced. Good stock goes back at the cost it left
/// with. A replacement is a new order. If receivables or inventory refuse, the reason is kept and POST /post retries.
/// </summary>
public sealed class SalesReturn : ApprovableEntity
{
    public const string RecordType = "sales.return";

    public const int PostingErrorMaxLength = 500;

    private readonly List<SalesReturnLine> _lines = [];

    private SalesReturn() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public string CustomerCode { get; private set; } = string.Empty;

    public Guid DeliveryId { get; private set; }

    public string DeliveryNumber { get; private set; } = string.Empty;

    /// <summary>The sales invoice to credit; null when what comes back was not invoiced yet.</summary>
    public Guid? InvoiceId { get; private set; }

    public string? InvoiceNumber { get; private set; }

    public DateOnly Date { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid? CreditNoteId { get; private set; }

    public string? CreditNoteNumber { get; private set; }

    /// <summary>Inventory receipt number (SR-...), when stock went back.</summary>
    public string? StockDocumentNumber { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostingError { get; private set; }

    public IReadOnlyList<SalesReturnLine> Lines => _lines;

    public bool IsPosted => PostedAt is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public string SourceKey => $"sales:rt:{Id:N}";

    /// <param name="earlier">The posted returns of the same order.</param>
    public static Result<SalesReturn> Create(
        string number, SalesOrder order, Delivery delivery, SalesInvoice? invoice, DateOnly date, string reason, IReadOnlyList<ReturnLineInput> lines, IReadOnlyList<SalesReturn> earlier)
    {
        if (lines.Count is 0 or > SalesOrder.MaxLines || lines.Select(l => l.LineNo).Distinct().Count() != lines.Count)
        {
            return SalesErrors.LinesRequired;
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 200)
        {
            return SalesErrors.ReturnReasonRequired;
        }

        if (!delivery.IsPosted)
        {
            return SalesErrors.NotDelivered(delivery.Number);
        }

        if (date < delivery.Date || date < invoice?.InvoiceDate)
        {
            return SalesErrors.ReturnTooEarly;
        }

        var made = new SalesReturn
        {
            Number = number,
            OrderId = order.Id,
            OrderNumber = order.Number,
            CustomerCode = order.CustomerCode,
            DeliveryId = delivery.Id,
            DeliveryNumber = delivery.Number,
            InvoiceId = invoice?.Id,
            InvoiceNumber = invoice?.Number,
            Date = date,
            Reason = reason.Trim(),
        };
        foreach (var input in lines)
        {
            var line = order.Line(input.LineNo);
            if (line.IsFailure)
            {
                return line.Error;
            }

            if (input.Quantity <= 0 || decimal.Round(input.Quantity, 4) != input.Quantity)
            {
                return SalesErrors.LineInvalid(input.LineNo);
            }

            made._lines.Add(new SalesReturnLine(made.Id, line.Value, input.Quantity, input.ToStock && line.Value.IsStock));
        }

        var fits = made.Fits(order, delivery, invoice, earlier);
        return fits.IsFailure ? fits.Error : made;
    }

    /// <summary>Not more than was delivered and did not come back before; and not more than was invoiced (or, without an invoice, not invoiced).</summary>
    public Result Fits(SalesOrder order, Delivery delivery, SalesInvoice? invoice, IReadOnlyList<SalesReturn> earlier)
    {
        foreach (var line in _lines)
        {
            var delivered = delivery.Lines.FirstOrDefault(l => l.OrderLineNo == line.OrderLineNo)?.Quantity ?? 0m;
            var back = Returned(earlier.Where(r => r.DeliveryId == DeliveryId), line.OrderLineNo);
            if (line.Quantity > delivered - back)
            {
                return SalesErrors.OverReturn(delivery.Number, line.OrderLineNo, delivered - back);
            }

            if (invoice is null)
            {
                var open = order.Line(line.OrderLineNo).Value.ToInvoice;
                if (line.Quantity > open)
                {
                    return SalesErrors.ReturnNeedsInvoice(order.Number, line.OrderLineNo, open);
                }

                continue;
            }

            var billed = (invoice.Lines.FirstOrDefault(l => l.OrderLineNo == line.OrderLineNo)?.Quantity ?? 0m)
                - Returned(earlier.Where(r => r.InvoiceId == invoice.Id), line.OrderLineNo);
            if (line.Quantity > billed)
            {
                return SalesErrors.OverCredit(invoice.Number, line.OrderLineNo, billed);
            }
        }

        return Result.Success();
    }

    private static decimal Returned(IEnumerable<SalesReturn> returns, int lineNo) =>
        returns.SelectMany(r => r._lines).Where(l => l.OrderLineNo == lineNo).Sum(l => l.Quantity);

    public void LinkCreditNote(Guid id, string number) => (CreditNoteId, CreditNoteNumber) = (id, number);

    public void MarkPosted(string? stockDocumentNumber, DateTimeOffset now)
    {
        StockDocumentNumber = stockDocumentNumber;
        PostedAt = now;
        PostingError = null;
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;
}

public sealed class SalesReturnLine : Entity
{
    private SalesReturnLine() { } // EF Core

    internal SalesReturnLine(Guid returnId, SalesOrderLine line, decimal quantity, bool toStock)
    {
        ReturnId = returnId;
        OrderLineNo = line.LineNo;
        ItemCode = line.ItemCode;
        Description = line.Description;
        Quantity = quantity;
        UnitPrice = line.UnitPrice;
        ToStock = toStock;
    }

    public Guid ReturnId { get; private set; }

    public int OrderLineNo { get; private set; }

    public string? ItemCode { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public bool ToStock { get; private set; }
}
