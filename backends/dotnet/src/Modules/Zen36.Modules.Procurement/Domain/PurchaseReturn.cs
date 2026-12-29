using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Procurement.Domain;

public sealed record ReturnLineInput(int LineNo, decimal Quantity);

/// <summary>
/// Goods (or services) of one goods receipt sent back to the supplier (approval per policy "proc.return"). What was invoiced is debited on
/// that supplier invoice's bill through a debit note, which finance approves; what was not invoiced yet is no longer expected on an invoice.
/// A replacement is a new order. If inventory or payables refuse, the reason is kept and POST /post retries.
/// </summary>
public sealed class PurchaseReturn : ApprovableEntity
{
    public const string RecordType = "proc.return";

    public const int PostingErrorMaxLength = 500;

    private readonly List<PurchaseReturnLine> _lines = [];

    private PurchaseReturn() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public string OrderNumber { get; private set; } = string.Empty;

    public string SupplierCode { get; private set; } = string.Empty;

    public Guid ReceiptId { get; private set; }

    public string ReceiptNumber { get; private set; } = string.Empty;

    /// <summary>The supplier invoice to debit; null when what goes back was not invoiced yet.</summary>
    public Guid? InvoiceId { get; private set; }

    public string? InvoiceNumber { get; private set; }

    public DateOnly Date { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public Guid? DebitNoteId { get; private set; }

    public string? DebitNoteNumber { get; private set; }

    /// <summary>Inventory issue number (SI-...), when stock went out.</summary>
    public string? StockDocumentNumber { get; private set; }

    public DateTimeOffset? PostedAt { get; private set; }

    public string? PostingError { get; private set; }

    public IReadOnlyList<PurchaseReturnLine> Lines => _lines;

    public bool IsPosted => PostedAt is not null;

    public bool ReadyToPost => Status == ApprovalStatus.Approved && !IsPosted;

    public string SourceKey => $"proc:rt:{Id:N}";

    /// <param name="earlier">The posted returns of the same order.</param>
    public static Result<PurchaseReturn> Create(
        string number, PurchaseOrder order, GoodsReceipt receipt, SupplierInvoice? invoice, DateOnly date, string reason, IReadOnlyList<ReturnLineInput> lines, IReadOnlyList<PurchaseReturn> earlier)
    {
        if (lines.Count is 0 or > PurchaseOrder.MaxLines || lines.Select(l => l.LineNo).Distinct().Count() != lines.Count)
        {
            return ProcErrors.LinesRequired;
        }

        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 200)
        {
            return ProcErrors.ReturnReasonRequired;
        }

        if (!receipt.IsPosted)
        {
            return ProcErrors.NotReceived(receipt.Number);
        }

        if (date < receipt.Date || date < invoice?.InvoiceDate)
        {
            return ProcErrors.ReturnTooEarly;
        }

        var made = new PurchaseReturn
        {
            Number = number,
            OrderId = order.Id,
            OrderNumber = order.Number,
            SupplierCode = order.SupplierCode,
            ReceiptId = receipt.Id,
            ReceiptNumber = receipt.Number,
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
                return ProcErrors.LineInvalid(input.LineNo);
            }

            made._lines.Add(new PurchaseReturnLine(made.Id, line.Value, input.Quantity));
        }

        var fits = made.Fits(order, receipt, invoice, earlier);
        return fits.IsFailure ? fits.Error : made;
    }

    /// <summary>Not more than was received and did not go back before; and not more than was invoiced (or, without an invoice, not invoiced).</summary>
    public Result Fits(PurchaseOrder order, GoodsReceipt receipt, SupplierInvoice? invoice, IReadOnlyList<PurchaseReturn> earlier)
    {
        foreach (var line in _lines)
        {
            var received = receipt.Lines.FirstOrDefault(l => l.OrderLineNo == line.OrderLineNo)?.Quantity ?? 0m;
            var back = Returned(earlier.Where(r => r.ReceiptId == ReceiptId), line.OrderLineNo);
            if (line.Quantity > received - back)
            {
                return ProcErrors.OverReturn(receipt.Number, line.OrderLineNo, received - back);
            }

            if (invoice is null)
            {
                var open = order.Line(line.OrderLineNo).Value.ToInvoice;
                if (line.Quantity > open)
                {
                    return ProcErrors.ReturnNeedsInvoice(order.Number, line.OrderLineNo, open);
                }

                continue;
            }

            var billed = (invoice.Lines.FirstOrDefault(l => l.OrderLineNo == line.OrderLineNo)?.Quantity ?? 0m)
                - Returned(earlier.Where(r => r.InvoiceId == invoice.Id), line.OrderLineNo);
            if (line.Quantity > billed)
            {
                return ProcErrors.OverCredit(invoice.Number, line.OrderLineNo, billed);
            }
        }

        return Result.Success();
    }

    private static decimal Returned(IEnumerable<PurchaseReturn> returns, int lineNo) =>
        returns.SelectMany(r => r._lines).Where(l => l.OrderLineNo == lineNo).Sum(l => l.Quantity);

    public void LinkDebitNote(Guid id, string number) => (DebitNoteId, DebitNoteNumber) = (id, number);

    public void MarkPosted(string? stockDocumentNumber, DateTimeOffset now)
    {
        StockDocumentNumber = stockDocumentNumber;
        PostedAt = now;
        PostingError = null;
    }

    public void MarkPostingFailed(string reason) =>
        PostingError = reason.Length > PostingErrorMaxLength ? reason[..PostingErrorMaxLength] : reason;
}

public sealed class PurchaseReturnLine : Entity
{
    private PurchaseReturnLine() { } // EF Core

    internal PurchaseReturnLine(Guid returnId, PurchaseOrderLine line, decimal quantity)
    {
        ReturnId = returnId;
        OrderLineNo = line.LineNo;
        ItemCode = line.ItemCode;
        Description = line.Description;
        Quantity = quantity;
        UnitPrice = line.UnitPrice;
    }

    public Guid ReturnId { get; private set; }

    public int OrderLineNo { get; private set; }

    public string? ItemCode { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }
}
