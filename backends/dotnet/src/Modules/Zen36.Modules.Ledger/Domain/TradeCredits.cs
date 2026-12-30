using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Ledger.Domain;

/// <summary>Receivables and payables are each other's mirror image: the same rules, debit and credit the other way round.</summary>
public enum TradeSide
{
    Receivable = 1,
    Payable = 2,
}

/// <summary>What a customer's (or our) leftover credit comes from.</summary>
public enum CreditKind
{
    /// <summary>A receipt from a customer or a payment to a supplier, the part not used for an invoice.</summary>
    Settlement = 1,

    /// <summary>A credit note to a customer or a debit note to a supplier.</summary>
    Note = 2,
}

/// <summary>An invoice or a bill, as something that can be paid or credited.</summary>
public interface IOpenDocument
{
    Guid Id { get; }

    string Number { get; }

    Guid PartyId { get; }

    DateOnly Date { get; }

    decimal GrossTotal { get; }

    decimal Outstanding { get; }

    /// <summary>Total of the posted credit (debit) notes made for it.</summary>
    decimal AmountCredited { get; }

    decimal? ExchangeRate { get; }

    bool IsPosted { get; }

    Result ApplyPayment(decimal amount);

    Result AddCredited(decimal amount);
}

/// <summary>A receipt, payment or note with credit that may be left over.</summary>
public interface ICreditSource
{
    Guid Id { get; }

    string Number { get; }

    CreditKind Kind { get; }

    Guid PartyId { get; }

    string PartyCode { get; }

    DateOnly Date { get; }

    string CurrencyCode { get; }

    decimal Amount { get; }

    /// <summary>What may still be used or refunded; 0 until it is posted.</summary>
    decimal Available { get; }

    decimal? ExchangeRate { get; }

    bool IsPosted { get; }

    Result UseCredit(decimal amount);
}

/// <summary>One priced line of a note, tax already worked out in the party's currency.</summary>
public sealed record TradeNoteLineSpec(string Description, string AccountCode, decimal Quantity, decimal UnitPrice, string? TaxCode, decimal Net, decimal Tax, decimal? BaseNet = null);

/// <summary>Everything of a note but its number, checked by the service.</summary>
public sealed record TradeNoteSpec(
    Guid PartyId, string PartyCode, string CurrencyCode, DateOnly Date, IOpenDocument? Document, string? PartyNumber, string Description, IReadOnlyList<TradeNoteLineSpec> Lines);

/// <summary>
/// A credit note to a customer or a debit note to a supplier: takes back all or part of an invoice or bill, or gives credit on its own.
/// Maker-checker; when Approved it posts the mirror image of the invoice and settles what is still owed on it. Whatever is left is credit,
/// for other invoices or to be refunded.
/// </summary>
public abstract class TradeNote : ApprovableEntity, ICreditSource
{
    private readonly List<TradeNoteLine> _lines = [];

    protected TradeNote()
    {
    }

    public abstract TradeSide Side { get; }

    public string Number { get; private set; } = string.Empty;

    public Guid? CustomerId { get; private set; }

    public Guid? SupplierId { get; private set; }

    public Guid PartyId => CustomerId ?? SupplierId ?? Guid.Empty;

    public string PartyCode { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    public Guid? ArInvoiceId { get; private set; }

    public Guid? ApBillId { get; private set; }

    public Guid? DocumentId => ArInvoiceId ?? ApBillId;

    /// <summary>Of the invoice or bill it is for.</summary>
    public string? DocumentNumber { get; private set; }

    /// <summary>The supplier's own credit note number, on debit notes.</summary>
    public string? PartyNumber { get; private set; }

    /// <summary>Licence code of the module it comes from; null when it was entered here.</summary>
    public string? SourceModule { get; private set; }

    /// <summary>That module's own number, e.g. of a return.</summary>
    public string? Reference { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal NetTotal { get; private set; }

    public decimal TaxTotal { get; private set; }

    public decimal GrossTotal { get; private set; }

    /// <summary>Settled on invoices or refunded so far.</summary>
    public decimal CreditUsed { get; private set; }

    /// <summary>Of the invoice it is for, else of its own date; set when posted.</summary>
    public decimal? ExchangeRate { get; private set; }

    public DateOnly? RateDate { get; private set; }

    public Guid? JournalId { get; private set; }

    public IReadOnlyList<TradeNoteLine> Lines => _lines;

    public bool IsPosted => JournalId is not null;

    public CreditKind Kind => CreditKind.Note;

    public decimal Amount => GrossTotal;

    public decimal Available => IsPosted ? GrossTotal - CreditUsed : 0;

    public static Result<TradeNote> Create(TradeSide side, string number, TradeNoteSpec spec)
    {
        TradeNote note = side == TradeSide.Receivable ? new ArCreditNote() : new ApDebitNote();
        if (string.IsNullOrWhiteSpace(spec.Description))
        {
            return LedgerErrors.NoteDescriptionRequired;
        }

        if (spec.Lines.Count == 0)
        {
            return LedgerErrors.NoteNeedsLines;
        }

        for (var i = 0; i < spec.Lines.Count; i++)
        {
            var l = spec.Lines[i];
            if (l.Quantity <= 0 || l.UnitPrice < 0 || l.Net < 0 || l.Tax < 0 || string.IsNullOrWhiteSpace(l.Description) || string.IsNullOrWhiteSpace(l.AccountCode))
            {
                return LedgerErrors.NoteLineInvalid(i + 1);
            }

            note._lines.Add(new TradeNoteLine(i + 1, l));
        }

        note.NetTotal = spec.Lines.Sum(l => l.Net);
        note.TaxTotal = spec.Lines.Sum(l => l.Tax);
        note.GrossTotal = note.NetTotal + note.TaxTotal;
        if (note.GrossTotal <= 0)
        {
            return LedgerErrors.NoteZero;
        }

        if (spec.Document is { } document)
        {
            var fits = CheckDocument(document, spec.PartyId, spec.Date, note.GrossTotal);
            if (fits.IsFailure)
            {
                return fits.Error;
            }
        }

        var receivable = note.Side == TradeSide.Receivable;
        note.Number = number;
        note.CustomerId = receivable ? spec.PartyId : null;
        note.SupplierId = receivable ? null : spec.PartyId;
        note.PartyCode = spec.PartyCode;
        note.CurrencyCode = spec.CurrencyCode;
        note.Date = spec.Date;
        note.ArInvoiceId = receivable ? spec.Document?.Id : null;
        note.ApBillId = receivable ? null : spec.Document?.Id;
        note.DocumentNumber = spec.Document?.Number;
        note.PartyNumber = string.IsNullOrWhiteSpace(spec.PartyNumber) ? null : spec.PartyNumber.Trim();
        note.Description = spec.Description.Trim();
        return note;
    }

    private static Result CheckDocument(IOpenDocument document, Guid partyId, DateOnly date, decimal gross)
    {
        if (document.PartyId != partyId)
        {
            return LedgerErrors.DocumentOfAnotherParty(document.Number);
        }

        if (!document.IsPosted)
        {
            return LedgerErrors.DocumentNotPosted(document.Number);
        }

        if (date < document.Date)
        {
            return LedgerErrors.DateBefore(document.Number, document.Date);
        }

        var left = document.GrossTotal - document.AmountCredited;
        return gross > left ? LedgerErrors.NoteTooLarge(document.Number, left) : Result.Success();
    }

    public void SetSource(string sourceModule, string reference) => (SourceModule, Reference) = (sourceModule, reference);

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(TradeNote copy)
    {
        if (SourceModule is not null)
        {
            return LedgerErrors.FromOtherModule(Number);
        }

        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        (CustomerId, SupplierId, PartyCode, CurrencyCode) = (copy.CustomerId, copy.SupplierId, copy.PartyCode, copy.CurrencyCode);
        (Date, ArInvoiceId, ApBillId, DocumentNumber) = (copy.Date, copy.ArInvoiceId, copy.ApBillId, copy.DocumentNumber);
        (PartyNumber, Description) = (copy.PartyNumber, copy.Description);
        (NetTotal, TaxTotal, GrossTotal) = (copy.NetTotal, copy.TaxTotal, copy.GrossTotal);
        _lines.Clear();
        _lines.AddRange(copy._lines);
        MarkEdited();
        return Result.Success();
    }

    /// <summary>
    /// Counts it against its invoice or bill, which must be locked and may have been paid or credited since the note was entered.
    /// Gives how much of what was still owed it settles.
    /// </summary>
    public Result<decimal> SettleDocument(IOpenDocument document)
    {
        var fits = CheckDocument(document, PartyId, Date, GrossTotal);
        if (fits.IsFailure)
        {
            return fits.Error;
        }

        var settles = Math.Min(GrossTotal, document.Outstanding);
        if (settles > 0)
        {
            var applied = document.ApplyPayment(settles);
            if (applied.IsFailure)
            {
                return applied.Error;
            }
        }

        var credited = document.AddCredited(GrossTotal);
        return credited.IsFailure ? credited.Error : settles;
    }

    public Result MarkPosted(Guid journalId, decimal rate, DateOnly? rateDate)
    {
        if (Status != ApprovalStatus.Approved || IsPosted)
        {
            return LedgerErrors.NotPostable(Number);
        }

        (JournalId, ExchangeRate, RateDate) = (journalId, rate, rateDate);
        return Result.Success();
    }

    public Result UseCredit(decimal amount)
    {
        if (amount <= 0 || amount > Available)
        {
            return LedgerErrors.CreditTooSmall(Number, Available);
        }

        CreditUsed += amount;
        return Result.Success();
    }
}

public sealed class ArCreditNote : TradeNote
{
    public const string RecordType = "fin.ar_credit_note";

    internal ArCreditNote()
    {
    }

    public override TradeSide Side => TradeSide.Receivable;
}

public sealed class ApDebitNote : TradeNote
{
    public const string RecordType = "fin.ap_debit_note";

    internal ApDebitNote()
    {
    }

    public override TradeSide Side => TradeSide.Payable;
}

public sealed class TradeNoteLine : Entity
{
    private TradeNoteLine()
    {
    }

    internal TradeNoteLine(int lineNo, TradeNoteLineSpec l) =>
        (LineNo, Description, AccountCode, Quantity, UnitPrice, TaxCode, Net, Tax, BaseNet) = (lineNo, l.Description.Trim(), l.AccountCode.Trim(), l.Quantity, l.UnitPrice, l.TaxCode, l.Net, l.Tax, l.BaseNet);

    public Guid TradeNoteId { get; private set; }

    public int LineNo { get; private set; }

    public string Description { get; private set; } = string.Empty;

    /// <summary>Income (receivables), expense or asset (payables) that is taken back.</summary>
    public string AccountCode { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public string? TaxCode { get; private set; }

    public decimal Net { get; private set; }

    public decimal Tax { get; private set; }

    /// <summary>What is taken back in the base currency, when another module booked that before at another rate; null: at the rate of the note.</summary>
    public decimal? BaseNet { get; private set; }
}

/// <summary>
/// Leftover credit paid out: money back to a customer, or money back from a supplier. One receipt, payment or note at a time.
/// Maker-checker; when it posts, the credit must still be there.
/// </summary>
public abstract class TradeRefund : ApprovableEntity
{
    protected TradeRefund()
    {
    }

    public abstract TradeSide Side { get; }

    public string Number { get; private set; } = string.Empty;

    public string PartyCode { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public string BankAccountCode { get; private set; } = string.Empty;

    public string? Reference { get; private set; }

    public Guid? ArReceiptId { get; private set; }

    public Guid? ApPaymentId { get; private set; }

    public Guid? TradeNoteId { get; private set; }

    public CreditKind SourceKind => TradeNoteId is null ? CreditKind.Settlement : CreditKind.Note;

    public Guid SourceId => TradeNoteId ?? ArReceiptId ?? ApPaymentId ?? Guid.Empty;

    /// <summary>Of the receipt, payment or note the credit comes from.</summary>
    public string SourceNumber { get; private set; } = string.Empty;

    public decimal? ExchangeRate { get; private set; }

    public DateOnly? RateDate { get; private set; }

    public Guid? JournalId { get; private set; }

    public bool IsPosted => JournalId is not null;

    public static Result<TradeRefund> Create(
        TradeSide side, string number, ICreditSource source, DateOnly date, decimal amount, int currencyDecimals, string bankAccountCode, string? reference)
    {
        TradeRefund refund = side == TradeSide.Receivable ? new ArRefund() : new ApRefund();
        if (amount <= 0 || decimal.Round(amount, currencyDecimals) != amount)
        {
            return LedgerErrors.CurrencyAmountInvalid(source.CurrencyCode, currencyDecimals);
        }

        if (amount > source.Available)
        {
            return LedgerErrors.CreditTooSmall(source.Number, source.Available);
        }

        if (date < source.Date)
        {
            return LedgerErrors.DateBefore(source.Number, source.Date);
        }

        var note = source.Kind == CreditKind.Note;
        refund.Number = number;
        refund.PartyCode = source.PartyCode;
        refund.Date = date;
        refund.CurrencyCode = source.CurrencyCode;
        refund.Amount = amount;
        refund.BankAccountCode = bankAccountCode.Trim();
        refund.Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        refund.TradeNoteId = note ? source.Id : null;
        refund.ArReceiptId = !note && refund.Side == TradeSide.Receivable ? source.Id : null;
        refund.ApPaymentId = !note && refund.Side == TradeSide.Payable ? source.Id : null;
        refund.SourceNumber = source.Number;
        return refund;
    }

    /// <summary>Takes over everything but the number from a freshly checked copy, while this one still waits for approval.</summary>
    public Result Correct(TradeRefund copy)
    {
        var allowed = EnsureCanCorrect();
        if (allowed.IsFailure)
        {
            return allowed;
        }

        (PartyCode, Date, CurrencyCode, Amount) = (copy.PartyCode, copy.Date, copy.CurrencyCode, copy.Amount);
        (BankAccountCode, Reference) = (copy.BankAccountCode, copy.Reference);
        (ArReceiptId, ApPaymentId, TradeNoteId, SourceNumber) = (copy.ArReceiptId, copy.ApPaymentId, copy.TradeNoteId, copy.SourceNumber);
        MarkEdited();
        return Result.Success();
    }

    public Result MarkPosted(Guid journalId, decimal rate, DateOnly? rateDate)
    {
        if (Status != ApprovalStatus.Approved || IsPosted)
        {
            return LedgerErrors.NotPostable(Number);
        }

        (JournalId, ExchangeRate, RateDate) = (journalId, rate, rateDate);
        return Result.Success();
    }
}

public sealed class ArRefund : TradeRefund
{
    public const string RecordType = "fin.ar_refund";

    internal ArRefund()
    {
    }

    public override TradeSide Side => TradeSide.Receivable;
}

public sealed class ApRefund : TradeRefund
{
    public const string RecordType = "fin.ap_refund";

    internal ApRefund()
    {
    }

    public override TradeSide Side => TradeSide.Payable;
}

/// <summary>
/// One use of credit: for an invoice or bill, or paid out in a refund. Written once, never changed: together they are where a credit went.
/// The part of a receipt used when it was entered is in its allocations instead.
/// </summary>
public sealed class CreditUse : AuditableEntity
{
    private CreditUse()
    {
    }

    public TradeSide Side { get; private set; }

    public string PartyCode { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    public string CurrencyCode { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public Guid? ArReceiptId { get; private set; }

    public Guid? ApPaymentId { get; private set; }

    public Guid? TradeNoteId { get; private set; }

    public CreditKind SourceKind => TradeNoteId is null ? CreditKind.Settlement : CreditKind.Note;

    public Guid SourceId => TradeNoteId ?? ArReceiptId ?? ApPaymentId ?? Guid.Empty;

    public string SourceNumber { get; private set; } = string.Empty;

    public Guid? ArInvoiceId { get; private set; }

    public Guid? ApBillId { get; private set; }

    public Guid? DocumentId => ArInvoiceId ?? ApBillId;

    public Guid? TradeRefundId { get; private set; }

    /// <summary>Of the invoice, bill or refund it went to.</summary>
    public string TargetNumber { get; private set; } = string.Empty;

    /// <summary>The exchange difference, where the two were posted at different rates.</summary>
    public Guid? JournalId { get; private set; }

    public static CreditUse ForDocument(TradeSide side, ICreditSource source, IOpenDocument document, DateOnly date, decimal amount, Guid? journalId)
    {
        var use = From(side, source, date, amount, journalId);
        use.TargetNumber = document.Number;
        use.ArInvoiceId = side == TradeSide.Receivable ? document.Id : null;
        use.ApBillId = side == TradeSide.Payable ? document.Id : null;
        return use;
    }

    public static CreditUse ForRefund(ICreditSource source, TradeRefund refund, Guid journalId)
    {
        var use = From(refund.Side, source, refund.Date, refund.Amount, journalId);
        use.TargetNumber = refund.Number;
        use.TradeRefundId = refund.Id;
        return use;
    }

    private static CreditUse From(TradeSide side, ICreditSource source, DateOnly date, decimal amount, Guid? journalId)
    {
        var note = source.Kind == CreditKind.Note;
        return new CreditUse
        {
            Side = side,
            PartyCode = source.PartyCode,
            Date = date,
            CurrencyCode = source.CurrencyCode,
            Amount = amount,
            TradeNoteId = note ? source.Id : null,
            ArReceiptId = !note && side == TradeSide.Receivable ? source.Id : null,
            ApPaymentId = !note && side == TradeSide.Payable ? source.Id : null,
            SourceNumber = source.Number,
            JournalId = journalId,
        };
    }
}
