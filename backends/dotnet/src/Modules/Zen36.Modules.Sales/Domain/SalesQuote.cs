using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Sales.Domain;

public enum QuoteOutcome
{
    /// <summary>The customer has not answered. Past its last day it can only be extended.</summary>
    Open,

    /// <summary>An order was made from it.</summary>
    Ordered,

    Declined,
}

/// <summary>
/// A price offer (approval per policy "sales.quote") to a customer, or to somebody who is not one yet. Nothing is booked or reserved.
/// An order is made from it at these prices; when that order is rejected or cancelled the quote is open again.
/// </summary>
public sealed class SalesQuote : ApprovableEntity
{
    public const string RecordType = "sales.quote";

    private readonly List<SalesQuoteLine> _lines = [];

    private SalesQuote() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    /// <summary>Null: not a customer yet.</summary>
    public string? CustomerCode { get; private set; }

    public string CustomerName { get; private set; } = string.Empty;

    public string CurrencyCode { get; private set; } = string.Empty;

    public DateOnly QuoteDate { get; private set; }

    /// <summary>The last day it can be accepted.</summary>
    public DateOnly ValidUntil { get; private set; }

    public string? Reference { get; private set; }

    public string? Notes { get; private set; }

    public QuoteOutcome Outcome { get; private set; } = QuoteOutcome.Open;

    public string? DeclineReason { get; private set; }

    public Guid? OrderId { get; private set; }

    public string? OrderNumber { get; private set; }

    public decimal NetTotal { get; private set; }

    /// <summary>With the tax rates of the day it was made; the invoice works out its own.</summary>
    public decimal TaxTotal { get; private set; }

    public IReadOnlyList<SalesQuoteLine> Lines => _lines;

    public static Result<SalesQuote> Create(
        string number, string? customerCode, string? customerName, string currencyCode, DateOnly quoteDate, DateOnly validUntil, string? reference, string? notes,
        IReadOnlyList<OrderLineInput> lines, int decimals)
    {
        if (lines.Count is 0 or > SalesOrder.MaxLines)
        {
            return SalesErrors.LinesRequired;
        }

        if (validUntil < quoteDate)
        {
            return SalesErrors.ValidUntilInvalid;
        }

        if (string.IsNullOrWhiteSpace(customerName) || customerName.Trim().Length > 200)
        {
            return SalesErrors.QuoteNeedsName;
        }

        if (reference?.Trim().Length > 50 || notes?.Trim().Length > 500)
        {
            return SalesErrors.ReferenceTooLong;
        }

        var quote = new SalesQuote
        {
            Number = number, CustomerCode = customerCode, CustomerName = customerName.Trim(), CurrencyCode = currencyCode, QuoteDate = quoteDate, ValidUntil = validUntil,
            Reference = Clean(reference), Notes = Clean(notes),
        };
        for (var i = 0; i < lines.Count; i++)
        {
            var line = LinePrice.Check(lines[i], i + 1, decimals);
            if (line.IsFailure)
            {
                return line.Error;
            }

            quote._lines.Add(new SalesQuoteLine(quote.Id, i + 1, line.Value));
        }

        quote.NetTotal = quote._lines.Sum(l => l.Net);
        return quote;
    }

    /// <summary>The tax of each line, in line order.</summary>
    public void SetTax(IReadOnlyList<decimal> taxes)
    {
        for (var i = 0; i < _lines.Count; i++)
        {
            _lines[i].Tax = taxes[i];
        }

        TaxTotal = taxes.Sum();
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(SalesQuote copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        (CustomerCode, CustomerName, CurrencyCode, QuoteDate, ValidUntil) = (copy.CustomerCode, copy.CustomerName, copy.CurrencyCode, copy.QuoteDate, copy.ValidUntil);
        (Reference, Notes, NetTotal, TaxTotal) = (copy.Reference, copy.Notes, copy.NetTotal, copy.TaxTotal);
        _lines.Clear();
        foreach (var line in copy._lines)
        {
            line.QuoteId = Id;
            _lines.Add(line);
        }

        MarkEdited();
        return Result.Success();
    }

    private Result EnsureOpen() =>
        Status == ApprovalStatus.Approved && Outcome == QuoteOutcome.Open ? Result.Success() : SalesErrors.QuoteNotOpen(Number);

    /// <summary>Accepted: this order was made from it.</summary>
    public Result Order(SalesOrder order, DateOnly today)
    {
        var open = EnsureOpen();
        if (open.IsFailure)
        {
            return open;
        }

        if (ValidUntil < today)
        {
            return SalesErrors.QuoteExpired(Number, ValidUntil);
        }

        if ((CustomerCode is not null && CustomerCode != order.CustomerCode) || CurrencyCode != order.CurrencyCode)
        {
            return SalesErrors.QuoteForOther(Number, CustomerCode ?? CustomerName, CurrencyCode);
        }

        (Outcome, OrderId, OrderNumber) = (QuoteOutcome.Ordered, order.Id, order.Number);
        return Result.Success();
    }

    /// <summary>Its order came to nothing.</summary>
    public void Reopen(Guid orderId)
    {
        if (OrderId == orderId)
        {
            (Outcome, OrderId, OrderNumber) = (QuoteOutcome.Open, null, null);
        }
    }

    public Result Decline(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 200)
        {
            return SalesErrors.DeclineReasonRequired;
        }

        var open = EnsureOpen();
        if (open.IsSuccess)
        {
            (Outcome, DeclineReason) = (QuoteOutcome.Declined, reason.Trim());
        }

        return open;
    }

    /// <summary>The same prices for longer.</summary>
    public Result Extend(DateOnly validUntil, DateOnly today)
    {
        var open = EnsureOpen();
        if (open.IsFailure)
        {
            return open;
        }

        if (validUntil <= ValidUntil || validUntil < today)
        {
            return SalesErrors.ValidUntilInvalid;
        }

        ValidUntil = validUntil;
        return Result.Success();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed class SalesQuoteLine : Entity
{
    private SalesQuoteLine() { } // EF Core

    internal SalesQuoteLine(Guid quoteId, int lineNo, LinePrice line)
    {
        (QuoteId, LineNo, ItemCode, IncomeAccountCode, Description, Quantity) = (quoteId, lineNo, line.ItemCode, line.IncomeAccountCode, line.Description, line.Quantity);
        (BasePrice, DiscountPercent, UnitPrice, AgreedPrice, TaxCode, Net) = (line.BasePrice, line.DiscountPercent, line.UnitPrice, line.AgreedPrice, line.TaxCode, line.Net);
        (OfferCode, OfferName) = (line.OfferCode, line.OfferName);
    }

    public Guid QuoteId { get; internal set; }

    public int LineNo { get; private set; }

    public string? ItemCode { get; private set; }

    public string IncomeAccountCode { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal BasePrice { get; private set; }

    public decimal DiscountPercent { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal? AgreedPrice { get; private set; }

    /// <summary>The offer in the unit price; the name as the customer read it that day.</summary>
    public string? OfferCode { get; private set; }

    public string? OfferName { get; private set; }

    public string? TaxCode { get; private set; }

    public decimal Net { get; private set; }

    public decimal Tax { get; internal set; }
}
