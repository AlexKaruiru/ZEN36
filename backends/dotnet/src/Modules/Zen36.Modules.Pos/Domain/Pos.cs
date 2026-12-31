using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Pos.Domain;

public static class PosErrors
{
    public static readonly Error TextInvalid = Error.Validation(
        "pos.text_invalid", "Codes 1 to 20 characters (letters, digits, - _); names 1 to 100; references 100; reasons 500.");

    public static readonly Error AmountInvalid = Error.Validation("pos.amount_invalid", "Amounts and prices are 0 or more with at most 2 decimals; quantities above 0 with at most 4 decimals.");

    public static readonly Error SaleEmpty = Error.Validation("pos.sale_empty", "A sale needs at least one line and one payment.");

    public static readonly Error HeldSaleEmpty = Error.Validation("pos.held_sale_empty", "A held sale needs 1 to 500 lines.");

    public static readonly Error HeldSaleGone = Error.Conflict("pos.held_sale_gone", "This sale was already recalled or discarded.");

    public static Error HeldSaleNotFound(Guid id) => Error.NotFound("pos.held_sale_not_found", $"Held sale {id} was not found.");

    public static readonly Error CashMovementVoided = Error.Rule("pos.cash_movement_voided", "This is already voided.");

    public static Error CashMovementNotFound(Guid id) => Error.NotFound("pos.cash_movement_not_found", $"Cash movement {id} was not found.");

    public static Error CashReasonNotFound(string code) => Error.NotFound("pos.cash_reason_not_found", $"Cash reason {code} was not found or is inactive.");

    public static Error CashReasonExists(string code) => Error.Conflict("pos.cash_reason_exists", $"Cash reason {code} already exists.");

    public static Error CashReasonAccountInvalid(string code) =>
        Error.Rule("pos.cash_reason_account_invalid", $"GL account {code} must exist, be active and not be a till's own cash account.");

    public static Error CashOverLimit(string reason, decimal limit) => Error.Rule("pos.cash_over_limit", $"At most {limit:0.00} at one time for \"{reason}\".");

    public static readonly Error CashAccountRule = Error.Validation("pos.cash_account_rule", "Cash methods use the till's cash account (no account); other methods need one.");

    public static Error Underpaid(decimal total, decimal paid) => Error.Rule("pos.underpaid", $"Paid {paid:0.00} is less than the total {total:0.00}.");

    public static Error ChangeWithoutCash(decimal change) => Error.Rule("pos.change_without_cash", $"Change {change:0.00} can only come from cash tendered.");

    public static Error TillNotFound(string code) => Error.NotFound("pos.till_not_found", $"Till {code} was not found or is inactive.");

    public static Error TillExists(string code) => Error.Conflict("pos.till_exists", $"Till {code} already exists.");

    public static Error MethodNotFound(string code) => Error.NotFound("pos.method_not_found", $"Payment method {code} was not found or is inactive.");

    public static Error MethodExists(string code) => Error.Conflict("pos.method_exists", $"Payment method {code} already exists.");

    public static Error ShiftNotFound(Guid id) => Error.NotFound("pos.shift_not_found", $"Shift {id} was not found.");

    /// <summary>Without pos.shifts.view_all a user works on their own shifts only.</summary>
    public static Error ShiftNotYours(string number) => Error.Forbidden("pos.shift_not_yours", $"Shift {number} belongs to another cashier.");

    public static readonly Error CashierNotYou = Error.Forbidden("pos.cashier_not_you", "You can open a shift only in your own name.");

    public static Error ShiftOpenOnTill(string till) => Error.Conflict("pos.shift_open_on_till", $"Till {till} already has an open shift.");

    public static Error ShiftClosed(string number) => Error.Rule("pos.shift_closed", $"Shift {number} is closed.");

    public static Error ShiftNotClosed(string number) => Error.Rule("pos.shift_not_closed", $"Shift {number} has not been counted and closed yet.");

    public static Error SaleNotFound(Guid id) => Error.NotFound("pos.sale_not_found", $"Sale {id} was not found.");

    public static Error SaleVoided(string number) => Error.Rule("pos.sale_voided", $"Sale {number} is already voided.");

    public static Error SaleTimeInvalid(string shift) => Error.Rule("pos.sale_time_invalid", $"The sale time must fall inside shift {shift} (not before it opened, not in the future).");

    public static Error ItemsNotFound(IEnumerable<string> codes) => Error.NotFound("pos.items_not_found", $"Items not found or inactive: {string.Join(", ", codes)}.");

    public static Error PackNotFound(string item, string pack) => Error.NotFound("pos.pack_not_found", $"Item {item} has no pack '{pack}'.");

    public static Error PriceFixed(string item, decimal price) => Error.Rule("pos.price_fixed", $"Item {item} sells at {price:0.00} with its own tax; you may not change that.");

    public static Error AccountInvalid(string code) => Error.Rule("pos.account_invalid", $"GL account {code} must exist, be active and be an Asset account.");

    internal static bool CodeOk(string? code) =>
        !string.IsNullOrWhiteSpace(code) && code.Trim().Length <= 20 && code.Trim().All(c => char.IsLetterOrDigit(c) || c is '-' or '_');

    internal static bool Required(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

    internal static string? Clean(string? value, int max, out bool ok)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        ok = trimmed is null || trimmed.Length <= max;
        return trimmed;
    }

    internal static bool Money(decimal amount) => amount >= 0 && decimal.Round(amount, 2) == amount;
}

public enum PaymentKind
{
    Cash,
    Card,
    Mobile,
    Voucher,
    Other,
}

/// <summary>How a customer pays. Cash lands in the till's cash account; every other method in its own (clearing) account.</summary>
public sealed class PaymentMethod : AuditableEntity
{
    private PaymentMethod() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public PaymentKind Kind { get; private set; }

    public string? AccountCode { get; private set; }

    public bool IsActive { get; private set; }

    public static Result<PaymentMethod> Create(string code, string name, PaymentKind kind, string? accountCode)
    {
        var account = PosErrors.Clean(accountCode, 20, out var ok);
        if (!PosErrors.CodeOk(code) || !PosErrors.Required(name, 100) || !ok)
        {
            return PosErrors.TextInvalid;
        }

        if ((kind == PaymentKind.Cash) != (account is null))
        {
            return PosErrors.CashAccountRule;
        }

        return new PaymentMethod { Code = code.Trim().ToUpperInvariant(), Name = name.Trim(), Kind = kind, AccountCode = account, IsActive = true };
    }

    public void SetActive(bool active) => IsActive = active;
}

/// <summary>A cash register: sells from one warehouse, keeps its cash in one GL account.</summary>
public sealed class Till : AuditableEntity
{
    private Till() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string WarehouseCode { get; private set; } = string.Empty;

    public string CashAccountCode { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public static Result<Till> Create(string code, string name, string warehouseCode, string cashAccountCode)
    {
        if (!PosErrors.CodeOk(code) || !PosErrors.Required(name, 100) || !PosErrors.CodeOk(warehouseCode) || !PosErrors.CodeOk(cashAccountCode))
        {
            return PosErrors.TextInvalid;
        }

        return new Till
        {
            Code = code.Trim().ToUpperInvariant(), Name = name.Trim(), WarehouseCode = warehouseCode.Trim().ToUpperInvariant(), CashAccountCode = cashAccountCode.Trim(),
            IsActive = true,
        };
    }

    public void SetActive(bool active) => IsActive = active;
}

public enum ShiftStatus
{
    Open,

    /// <summary>Selling has ended and the till is free for the next shift; the drawer is still to be counted.</summary>
    Counting,
    Closed,
}

/// <summary>
/// One cashier's session on a till. Closing counts the cash (cash-up): expected = opening float + cash taken - change given.
/// The shift then posts once to the ledger and issues its stock once (both idempotent on the shift id).
/// </summary>
public sealed class Shift : AuditableEntity
{
    private Shift() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid TillId { get; private set; }

    public string TillCode { get; private set; } = string.Empty;

    public string Cashier { get; private set; } = string.Empty;

    public DateTimeOffset OpenedAt { get; private set; }

    public decimal OpeningFloat { get; private set; }

    /// <summary>Put into the drawer other than by selling, see <see cref="CashMovement"/>.</summary>
    public decimal CashIn { get; private set; }

    public decimal CashOut { get; private set; }

    public ShiftStatus Status { get; private set; }

    /// <summary>When selling ended: the day it is booked on, also when the drawer is counted the next morning. Null on shifts closed before this was kept.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public decimal? ExpectedCash { get; private set; }

    public decimal? CountedCash { get; private set; }

    public decimal? Variance { get; private set; }

    public string? CloseNote { get; private set; }

    public long? JournalNumber { get; private set; }

    public string? StockIssueNumber { get; private set; }

    /// <summary>True once the journal and the stock issue are both done (or there was nothing to post).</summary>
    public bool Posted { get; private set; }

    public string? PostingError { get; private set; }

    public static Result<Shift> Open(string number, Till till, string cashier, decimal openingFloat, DateTimeOffset now)
    {
        if (!PosErrors.Required(cashier, 100))
        {
            return PosErrors.TextInvalid;
        }

        if (!PosErrors.Money(openingFloat))
        {
            return PosErrors.AmountInvalid;
        }

        return new Shift { Number = number, TillId = till.Id, TillCode = till.Code, Cashier = cashier.Trim(), OpenedAt = now, OpeningFloat = openingFloat, Status = ShiftStatus.Open };
    }

    public bool IsOf(string? userName) => string.Equals(Cashier, userName, StringComparison.OrdinalIgnoreCase);

    /// <param name="amount">Negative: taken back.</param>
    internal Result MoveCash(CashDirection direction, decimal amount)
    {
        if (Status != ShiftStatus.Open)
        {
            return PosErrors.ShiftClosed(Number);
        }

        if (direction == CashDirection.In)
        {
            CashIn += amount;
        }
        else
        {
            CashOut += amount;
        }

        return Result.Success();
    }

    /// <summary>Frees the till; the drawer is counted later, see <see cref="Close"/>. Doing it twice changes nothing.</summary>
    public Result EndSelling(DateTimeOffset now)
    {
        if (Status == ShiftStatus.Closed)
        {
            return PosErrors.ShiftClosed(Number);
        }

        Status = ShiftStatus.Counting;
        EndedAt ??= now;
        return Result.Success();
    }

    public Result Close(decimal countedCash, decimal cashTaken, string? note, DateTimeOffset now)
    {
        if (Status == ShiftStatus.Closed)
        {
            return PosErrors.ShiftClosed(Number);
        }

        var text = PosErrors.Clean(note, 500, out var ok);
        if (!ok)
        {
            return PosErrors.TextInvalid;
        }

        if (!PosErrors.Money(countedCash))
        {
            return PosErrors.AmountInvalid;
        }

        Status = ShiftStatus.Closed;
        EndedAt ??= now;
        ClosedAt = now;
        ExpectedCash = OpeningFloat + cashTaken + CashIn - CashOut;
        CountedCash = countedCash;
        Variance = countedCash - ExpectedCash;
        CloseNote = text;
        return Result.Success();
    }

    public void RecordPosting(long? journalNumber, string? stockIssueNumber, bool journalDone, bool stockDone, string? error)
    {
        JournalNumber = journalNumber ?? JournalNumber;
        StockIssueNumber = stockIssueNumber ?? StockIssueNumber;
        Posted = journalDone && stockDone;
        PostingError = Posted ? null : error;
    }
}

public enum SaleStatus
{
    Completed,
    Voided,
}

/// <summary>
/// A receipt. Prices are tax-inclusive (shelf prices); net and tax are split per line when sold. ClientReference is the
/// till's own id for the sale, so a till that sold offline can sync again without selling twice.
/// </summary>
public sealed class PosSale : AuditableEntity
{
    private readonly List<PosSaleLine> _lines = [];
    private readonly List<PosPayment> _payments = [];

    private PosSale() { } // EF Core

    public string Number { get; private set; } = string.Empty;

    public Guid ShiftId { get; private set; }

    public string ClientReference { get; private set; } = string.Empty;

    public DateTimeOffset SoldAt { get; private set; }

    public string? CustomerName { get; private set; }

    public decimal Total { get; private set; }

    public decimal Change { get; private set; }

    public SaleStatus Status { get; private set; }

    public string? VoidReason { get; private set; }

    public IReadOnlyList<PosSaleLine> Lines => _lines;

    public IReadOnlyList<PosPayment> Payments => _payments;

    /// <summary>Cash that stays in the drawer: cash tendered minus change.</summary>
    public decimal CashTaken => _payments.Where(p => p.Kind == PaymentKind.Cash).Sum(p => p.Amount) - Change;

    public static Result<PosSale> Create(
        string number, Shift shift, string clientReference, DateTimeOffset soldAt, string? customerName, IReadOnlyList<PosSaleLine> lines,
        IReadOnlyList<PosPayment> payments)
    {
        var customer = PosErrors.Clean(customerName, 100, out var ok);
        if (!PosErrors.Required(clientReference, 100) || !ok)
        {
            return PosErrors.TextInvalid;
        }

        if (lines.Count == 0 || payments.Count == 0)
        {
            return PosErrors.SaleEmpty;
        }

        if (shift.Status != ShiftStatus.Open)
        {
            return PosErrors.ShiftClosed(shift.Number);
        }

        var total = lines.Sum(l => l.Gross);
        var paid = payments.Sum(p => p.Amount);
        if (paid < total)
        {
            return PosErrors.Underpaid(total, paid);
        }

        var change = paid - total;
        if (change > payments.Where(p => p.Kind == PaymentKind.Cash).Sum(p => p.Amount))
        {
            return PosErrors.ChangeWithoutCash(change);
        }

        var sale = new PosSale
        {
            Number = number, ShiftId = shift.Id, ClientReference = clientReference.Trim(), SoldAt = soldAt, CustomerName = customer, Total = total, Change = change,
            Status = SaleStatus.Completed,
        };
        foreach (var line in lines)
        {
            line.SaleId = sale.Id;
            sale._lines.Add(line);
        }

        foreach (var payment in payments)
        {
            payment.SaleId = sale.Id;
            sale._payments.Add(payment);
        }

        return sale;
    }

    /// <summary>Only while the shift is open: after cash-up, a refund is a new transaction.</summary>
    public Result Void(Shift shift, string reason)
    {
        if (shift.Status != ShiftStatus.Open)
        {
            return PosErrors.ShiftClosed(shift.Number);
        }

        if (Status == SaleStatus.Voided)
        {
            return PosErrors.SaleVoided(Number);
        }

        if (!PosErrors.Required(reason, 500))
        {
            return PosErrors.TextInvalid;
        }

        Status = SaleStatus.Voided;
        VoidReason = reason.Trim();
        return Result.Success();
    }
}

public sealed class PosSaleLine : Entity
{
    private PosSaleLine() { } // EF Core

    public Guid SaleId { get; internal set; }

    public int LineNo { get; private set; }

    public string ItemCode { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal Gross { get; private set; }

    public decimal Net { get; private set; }

    public decimal Tax { get; private set; }

    public string? TaxCode { get; private set; }

    public string? OutputTaxAccountCode { get; private set; }

    /// <summary>What was sold, such as Carton; null: units.</summary>
    public string? Pack { get; private set; }

    /// <summary>Units in one of what was sold.</summary>
    public decimal PackSize { get; private set; } = 1m;

    /// <summary>The item's fixed price, when it was sold at another one.</summary>
    public decimal? ListPrice { get; private set; }

    /// <summary>Taken off by an offer, with tax.</summary>
    public decimal Discount { get; private set; }

    public string? OfferCode { get; private set; }

    /// <summary>As the customer read it that day.</summary>
    public string? OfferName { get; private set; }

    /// <summary>What leaves the stock.</summary>
    public decimal Units => Quantity * PackSize;

    /// <summary>Gross = quantity x tax-inclusive unit price, rounded to cents; the caller splits net and tax with the tax code.</summary>
    public static Result<PosSaleLine> Create(
        int lineNo, string itemCode, string description, decimal quantity, decimal unitPrice, string? pack = null, decimal packSize = 1m, decimal? listPrice = null)
    {
        if (!PosErrors.Required(itemCode, 30) || !PosErrors.Required(description, 200))
        {
            return PosErrors.TextInvalid;
        }

        if (quantity <= 0 || decimal.Round(quantity, 4) != quantity || decimal.Round(quantity * packSize, 4) != quantity * packSize || !PosErrors.Money(unitPrice))
        {
            return PosErrors.AmountInvalid;
        }

        var gross = decimal.Round(quantity * unitPrice, 2, MidpointRounding.AwayFromZero);
        return new PosSaleLine
        {
            LineNo = lineNo, ItemCode = itemCode.Trim().ToUpperInvariant(), Description = description.Trim(), Quantity = quantity, UnitPrice = unitPrice, Gross = gross, Net = gross,
            Pack = pack, PackSize = packSize, ListPrice = listPrice,
        };
    }

    /// <summary>Before the tax is split.</summary>
    public void ApplyOffer(string code, string name, decimal discount)
    {
        (OfferCode, OfferName, Discount) = (code, name, discount);
        Gross -= discount;
        Net = Gross;
    }

    public void ApplyTax(string taxCode, decimal net, decimal tax, string? outputAccountCode)
    {
        TaxCode = taxCode;
        Net = net;
        Tax = tax;
        OutputTaxAccountCode = outputAccountCode;
    }
}

public sealed class PosPayment : Entity
{
    private PosPayment() { } // EF Core

    public PosPayment(string methodCode, PaymentKind kind, string? accountCode, decimal amount, string? reference)
    {
        MethodCode = methodCode;
        Kind = kind;
        AccountCode = accountCode;
        Amount = amount;
        Reference = reference;
    }

    public Guid SaleId { get; internal set; }

    public string MethodCode { get; private set; } = string.Empty;

    public PaymentKind Kind { get; private set; }

    /// <summary>Null for cash (the till's cash account).</summary>
    public string? AccountCode { get; private set; }

    public decimal Amount { get; private set; }

    /// <summary>Card approval code, mobile money transaction id, voucher number.</summary>
    public string? Reference { get; private set; }
}
