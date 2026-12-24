using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Tax.Domain;

public static class TaxErrors
{
    public static Error Invalid(string message) => Error.Validation("tax.invalid", message);

    public static Error NotFound(string what, string key) => Error.NotFound("tax.not_found", $"{what} '{key}' was not found.");

    public static Error Exists(string what, string key) => Error.Conflict("tax.exists", $"{what} '{key}' already exists.");

    public static Error ReturnFiled(string code, string period) => Error.Rule("tax.return_filed", $"The {code} return for {period} is filed: nothing that counts in it can change.");

    public static Error ReturnNotFiled(string code, string period) => Error.Rule("tax.return_not_filed", $"The {code} return for {period} is not filed yet.");

    public static Error PeriodOpen(string period) => Error.Rule("tax.period_open", $"{period} has not ended: prepare its return after the month end.");

    public static Error FiguresChanged(string code, string period) =>
        Error.Rule("tax.figures_changed", $"The figures of the {code} return for {period} changed after it was prepared: prepare it again before filing.");

    public static readonly Error EtimsOff = Error.Rule("tax.etims_off", "eTIMS sending is off (Tax:Etims:Mode). Set it to Simulate for testing; live OSCU/VSCU is not built yet.");

    internal static Result Code(string? value, int max, string what, out string normalized)
    {
        normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length is 0 || normalized.Length > max || normalized.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '/' or '_'))
            ? Invalid($"{what}: 1 to {max} letters, digits, '-', '/' or '_'.")
            : Result.Success();
    }

    internal static Result Text(string? value, int max, string what) =>
        string.IsNullOrWhiteSpace(value) || value.Trim().Length > max ? Invalid($"{what}: 1 to {max} characters.") : Result.Success();

    internal static bool Money(decimal value) => value >= 0 && decimal.Round(value, 2) == value;
}

/// <summary>How a return's figures are worked out.</summary>
public enum ObligationKind
{
    /// <summary>From posted sales and purchases (output - input - withholding VAT credits - credit brought forward).</summary>
    Vat = 1,

    /// <summary>Sum of withholding income tax certificates issued in the month.</summary>
    WithholdingTax = 2,

    /// <summary>Sum of withholding VAT certificates issued in the month.</summary>
    WithholdingVat = 3,

    /// <summary>Amount entered when preparing (PAYE, NSSF, SHIF, housing levy, turnover tax until payroll feeds them).</summary>
    Manual = 4,
}

/// <summary>A monthly tax the business files and pays, due on a day of the following month.</summary>
public sealed class TaxObligation : AuditableEntity
{
    private TaxObligation() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public ObligationKind Kind { get; private set; }

    /// <summary>Day of the month after the period (1-28).</summary>
    public int DueDay { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>The first month to file, as its first day (e.g. when the business registered). Null: every month.</summary>
    public DateOnly? StartsOn { get; private set; }

    public static Result<TaxObligation> Create(string? code, string? name, ObligationKind kind, int dueDay, DateOnly? startsOn = null)
    {
        if (TaxErrors.Code(code, 20, "Obligation code", out var c).IsFailure || TaxErrors.Text(name, 100, "Obligation name").IsFailure || !Enum.IsDefined(kind) || dueDay is < 1 or > 28)
        {
            return TaxErrors.Invalid("Obligation: code, name, kind and a due day 1-28 of the following month.");
        }

        return new TaxObligation { Code = c, Name = name!.Trim(), Kind = kind, DueDay = dueDay, IsActive = true, StartsOn = MonthOf(startsOn) };
    }

    public Result Update(string? name, int dueDay, bool isActive, DateOnly? startsOn)
    {
        if (TaxErrors.Text(name, 100, "Obligation name").IsFailure || dueDay is < 1 or > 28)
        {
            return TaxErrors.Invalid("Obligation: a name and a due day 1-28.");
        }

        (Name, DueDay, IsActive, StartsOn) = (name!.Trim(), dueDay, isActive, MonthOf(startsOn));
        return Result.Success();
    }

    public bool Covers(int year, int month) => StartsOn is null || new DateOnly(year, month, 1) >= StartsOn;

    private static DateOnly? MonthOf(DateOnly? day) => day is { } d ? new DateOnly(d.Year, d.Month, 1) : null;

    public DateOnly DueDate(int year, int month) => new DateOnly(year, month, 1).AddMonths(1).AddDays(DueDay - 1);
}

public enum ReturnStatus
{
    Draft = 1,
    Filed = 2,
    Paid = 3,
}

/// <summary>One obligation's return for a month: prepared (recomputed while Draft), filed with the acknowledgement, then paid.</summary>
public sealed class TaxReturn : AuditableEntity
{
    private TaxReturn() { } // EF Core

    public TaxReturn(string obligationCode, int year, int month) => (ObligationCode, Year, Month, Status) = (obligationCode, year, month, ReturnStatus.Draft);

    public string ObligationCode { get; private set; } = string.Empty;

    public int Year { get; private set; }

    public int Month { get; private set; }

    public ReturnStatus Status { get; private set; }

    public decimal TaxableSales { get; private set; }

    public decimal ZeroRatedSales { get; private set; }

    public decimal ExemptSales { get; private set; }

    public decimal OutputTax { get; private set; }

    public decimal TaxablePurchases { get; private set; }

    public decimal InputTax { get; private set; }

    public decimal WithholdingCredits { get; private set; }

    public decimal CreditBroughtForward { get; private set; }

    public decimal Payable { get; private set; }

    public decimal CreditCarriedForward { get; private set; }

    public string? AcknowledgementNo { get; private set; }

    public DateTimeOffset? FiledAt { get; private set; }

    public string? FiledBy { get; private set; }

    public string? PaymentReference { get; private set; }

    public DateOnly? PaidOn { get; private set; }

    public string Period => $"{Year:0000}-{Month:00}";

    public VatFigures Figures => new(TaxableSales, ZeroRatedSales, ExemptSales, OutputTax, TaxablePurchases, InputTax, WithholdingCredits, CreditBroughtForward, Payable, CreditCarriedForward);

    public Result SetFigures(VatFigures f)
    {
        if (Status != ReturnStatus.Draft)
        {
            return TaxErrors.ReturnFiled(ObligationCode, Period);
        }

        (TaxableSales, ZeroRatedSales, ExemptSales, OutputTax, TaxablePurchases, InputTax, WithholdingCredits, CreditBroughtForward, Payable, CreditCarriedForward) =
            (f.TaxableSales, f.ZeroRatedSales, f.ExemptSales, f.OutputTax, f.TaxablePurchases, f.InputTax, f.WithholdingCredits, f.CreditBroughtForward, f.Payable, f.CreditCarriedForward);
        return Result.Success();
    }

    public Result File(string? acknowledgementNo, string filedBy, DateTimeOffset at)
    {
        if (Status != ReturnStatus.Draft)
        {
            return TaxErrors.ReturnFiled(ObligationCode, Period);
        }

        if (TaxErrors.Text(acknowledgementNo, 50, "Acknowledgement number").IsFailure)
        {
            return TaxErrors.Invalid("Filing needs the acknowledgement number from the tax authority (up to 50 characters).");
        }

        (Status, AcknowledgementNo, FiledBy, FiledAt) = (ReturnStatus.Filed, acknowledgementNo!.Trim(), filedBy, at);
        return Result.Success();
    }

    public Result Pay(string? paymentReference, DateOnly paidOn)
    {
        if (Status != ReturnStatus.Filed)
        {
            return Status == ReturnStatus.Draft ? TaxErrors.ReturnNotFiled(ObligationCode, Period) : TaxErrors.Invalid($"The {ObligationCode} return for {Period} is already paid.");
        }

        if (TaxErrors.Text(paymentReference, 50, "Payment reference").IsFailure)
        {
            return TaxErrors.Invalid("Payment needs its reference (payment registration number, up to 50 characters).");
        }

        (Status, PaymentReference, PaidOn) = (ReturnStatus.Paid, paymentReference!.Trim(), paidOn);
        return Result.Success();
    }
}

public sealed record VatFigures(
    decimal TaxableSales,
    decimal ZeroRatedSales,
    decimal ExemptSales,
    decimal OutputTax,
    decimal TaxablePurchases,
    decimal InputTax,
    decimal WithholdingCredits,
    decimal CreditBroughtForward,
    decimal Payable,
    decimal CreditCarriedForward)
{
    public static VatFigures Amount(decimal payable) => new(0, 0, 0, 0, 0, 0, 0, 0, payable, 0);
}

public enum CertificateDirection
{
    /// <summary>A customer withheld tax from what they paid us (a credit for us).</summary>
    Received = 1,

    /// <summary>We withheld tax from a supplier's payment (we owe it to the tax authority).</summary>
    Issued = 2,
}

public enum WithholdingKind
{
    IncomeTax = 1,
    Vat = 2,
}

/// <summary>A withholding tax certificate (from iTax), received from a customer or issued to a supplier.</summary>
public sealed class WithholdingCertificate : AuditableEntity
{
    private WithholdingCertificate() { } // EF Core

    public CertificateDirection Direction { get; private set; }

    public WithholdingKind Kind { get; private set; }

    public string CertificateNo { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    public string PartyPin { get; private set; } = string.Empty;

    public string PartyName { get; private set; } = string.Empty;

    public string? InvoiceNumber { get; private set; }

    public decimal GrossAmount { get; private set; }

    public decimal TaxWithheld { get; private set; }

    public string? VoidedBy { get; private set; }

    public DateTimeOffset? VoidedAt { get; private set; }

    public string? VoidReason { get; private set; }

    /// <summary>Entered wrongly: it no longer counts, and its number can be entered again. The record itself stays.</summary>
    public Result Void(string? reason, string by, DateTimeOffset at)
    {
        if (VoidedAt is not null)
        {
            return TaxErrors.Invalid($"Certificate {CertificateNo} is already voided.");
        }

        if (TaxErrors.Text(reason, 200, "Reason").IsFailure)
        {
            return TaxErrors.Invalid("Voiding a certificate needs a reason (up to 200 characters).");
        }

        (VoidedBy, VoidedAt, VoidReason) = (by, at, reason!.Trim());
        return Result.Success();
    }

    public static Result<WithholdingCertificate> Create(CertificateDirection direction, WithholdingKind kind, string? certificateNo, DateOnly date, string? partyPin,
        string? partyName, string? invoiceNumber, decimal grossAmount, decimal taxWithheld)
    {
        if (!Enum.IsDefined(direction) || !Enum.IsDefined(kind) || TaxErrors.Code(certificateNo, 50, "Certificate number", out var no).IsFailure
            || TaxErrors.Code(partyPin, 20, "PIN", out var pin).IsFailure || TaxErrors.Text(partyName, 200, "Party name").IsFailure
            || invoiceNumber?.Trim().Length > 50 || !TaxErrors.Money(grossAmount) || grossAmount == 0 || !TaxErrors.Money(taxWithheld) || taxWithheld == 0 || taxWithheld > grossAmount)
        {
            return TaxErrors.Invalid("Certificate: direction, kind, number, PIN, party name, gross amount and tax withheld above 0 (no more than the gross), 2 decimals.");
        }

        return new WithholdingCertificate
        {
            Direction = direction, Kind = kind, CertificateNo = no, Date = date, PartyPin = pin, PartyName = partyName!.Trim(),
            InvoiceNumber = string.IsNullOrWhiteSpace(invoiceNumber) ? null : invoiceNumber.Trim(), GrossAmount = grossAmount, TaxWithheld = taxWithheld,
        };
    }
}

public enum EtimsStatus
{
    Pending = 1,
    Sent = 2,
    Failed = 3,
}

/// <summary>A sales invoice queued for the tax authority's e-invoicing (KRA eTIMS); the control number comes back on success.</summary>
public sealed class EtimsDocument : AuditableEntity
{
    private EtimsDocument() { } // EF Core

    public EtimsDocument(string documentNumber, DateOnly date, string customerName, string? customerPin, decimal net, decimal tax) =>
        (DocumentNumber, Date, CustomerName, CustomerPin, Net, Tax, Status) = (documentNumber, date, customerName, customerPin, net, tax, EtimsStatus.Pending);

    public string DocumentNumber { get; private set; } = string.Empty;

    public DateOnly Date { get; private set; }

    public string CustomerName { get; private set; } = string.Empty;

    public string? CustomerPin { get; private set; }

    public decimal Net { get; private set; }

    public decimal Tax { get; private set; }

    public EtimsStatus Status { get; private set; }

    public int Attempts { get; private set; }

    public string? LastError { get; private set; }

    public string? ControlNumber { get; private set; }

    public string? Signature { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public void Sent(string controlNumber, string? signature, DateTimeOffset at) =>
        (Status, Attempts, ControlNumber, Signature, SentAt, LastError) = (EtimsStatus.Sent, Attempts + 1, controlNumber, signature, at, null);

    /// <summary>It failed as often as allowed: gives it a fresh set of attempts.</summary>
    public void Retry() => (Status, Attempts) = (EtimsStatus.Pending, 0);

    public void Failed(string error) => (Status, Attempts, LastError) = (EtimsStatus.Failed, Attempts + 1, error.Length > 500 ? error[..500] : error);
}

/// <summary>VAT return maths: sales split standard / zero-rated / exempt by tax code; payable never negative (the rest carries forward).</summary>
public static class VatCalculator
{
    public sealed record Line(bool Sale, string? TaxCode, decimal Rate, decimal Net, decimal Tax);

    public static VatFigures Compute(IEnumerable<Line> lines, ISet<string> exemptCodes, decimal withholdingCredits, decimal creditBroughtForward)
    {
        decimal taxable = 0, zero = 0, exempt = 0, output = 0, purchases = 0, input = 0;
        foreach (var l in lines.Where(l => l.TaxCode is not null))
        {
            if (!l.Sale)
            {
                (purchases, input) = (purchases + (l.Rate > 0 ? l.Net : 0), input + l.Tax);
            }
            else if (l.Rate > 0)
            {
                (taxable, output) = (taxable + l.Net, output + l.Tax);
            }
            else if (exemptCodes.Contains(l.TaxCode!))
            {
                exempt += l.Net;
            }
            else
            {
                zero += l.Net;
            }
        }

        var due = output - input - withholdingCredits - creditBroughtForward;
        return new(taxable, zero, exempt, output, purchases, input, withholdingCredits, creditBroughtForward, Math.Max(0, due), Math.Max(0, -due));
    }
}
