using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Healthcare.Domain;

public enum VisitType
{
    Outpatient = 1,
    Inpatient = 2,
}

/// <summary>Where an open visit waits (the outpatient queue).</summary>
public enum VisitStage
{
    Triage = 1,
    Consultation = 2,
    Laboratory = 3,
    Imaging = 4,
    Pharmacy = 5,
    Ward = 6,
    Billing = 7,
}

/// <summary>
/// One encounter: outpatient, or inpatient once admitted to a bed. Charges collect while it is open; billing closes it
/// with an invoice to the patient and one to the payer for their shares.
/// </summary>
public sealed class Visit : AuditableEntity
{
    private Visit() { } // EF Core

    public Visit(string visitNo, Guid patientId, string payerCode, string? memberNo, string? branch, DateTimeOffset startedAt) =>
        (VisitNo, PatientId, PayerCode, MemberNo, Branch, StartedAt, Type, Stage) = (visitNo, patientId, payerCode, memberNo, branch, startedAt, VisitType.Outpatient, VisitStage.Triage);

    public string VisitNo { get; private set; } = string.Empty;

    public Guid PatientId { get; private set; }

    public VisitType Type { get; private set; }

    public VisitStage Stage { get; private set; }

    public string PayerCode { get; private set; } = string.Empty;

    public string? MemberNo { get; private set; }

    public string? PreAuthNo { get; private set; }

    public string? Branch { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public Guid? WardId { get; private set; }

    public string? BedNo { get; private set; }

    public DateTimeOffset? AdmittedAt { get; private set; }

    public DateTimeOffset? DischargedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public bool IsOpen => ClosedAt is null;

    public bool InBed => AdmittedAt is not null && DischargedAt is null;

    public void MoveTo(VisitStage stage) => Stage = stage;

    public void SetPreAuth(string? preAuthNo) => PreAuthNo = HmsErrors.Opt(preAuthNo);

    public void Admit(Guid wardId, string bedNo, DateTimeOffset at) => (Type, WardId, BedNo, AdmittedAt, Stage) = (VisitType.Inpatient, wardId, bedNo, at, VisitStage.Ward);

    public void Transfer(Guid wardId, string bedNo) => (WardId, BedNo) = (wardId, bedNo);

    public void Discharge(DateTimeOffset at) => (DischargedAt, Stage) = (at, VisitStage.Billing);

    public void Close(DateTimeOffset at) => ClosedAt = at;

    /// <summary>Open again because an invoice was rejected: charges can be corrected and billed once more.</summary>
    public void Reopen() => (ClosedAt, Stage) = (null, VisitStage.Billing);

    /// <summary>Nights in bed (at least one), counted by calendar date.</summary>
    public int BedDays(DateOnly until) => AdmittedAt is { } a ? Math.Max(1, until.DayNumber - DateOnly.FromDateTime(a.UtcDateTime).DayNumber) : 0;
}

public sealed class Vitals : AuditableEntity
{
    private Vitals() { } // EF Core

    public Guid VisitId { get; private set; }

    public DateTimeOffset TakenAt { get; private set; }

    public decimal? TemperatureC { get; private set; }

    public int? Pulse { get; private set; }

    public int? Systolic { get; private set; }

    public int? Diastolic { get; private set; }

    public int? RespiratoryRate { get; private set; }

    public int? SpO2 { get; private set; }

    public decimal? WeightKg { get; private set; }

    public decimal? HeightCm { get; private set; }

    public string TakenBy { get; private set; } = string.Empty;

    public static Result<Vitals> Take(Guid visitId, DateTimeOffset at, string by, decimal? temperatureC, int? pulse, int? systolic, int? diastolic, int? respiratoryRate,
        int? spO2, decimal? weightKg, decimal? heightCm)
    {
        if (temperatureC is < 25 or > 45 || pulse is < 20 or > 250 || systolic is < 40 or > 300 || diastolic is < 20 or > 200 || respiratoryRate is < 4 or > 80
            || spO2 is < 40 or > 100 || weightKg is <= 0 or > 400 || heightCm is < 20 or > 260 || (systolic is null) != (diastolic is null)
            || new object?[] { temperatureC, pulse, systolic, respiratoryRate, spO2, weightKg, heightCm }.All(v => v is null))
        {
            return HmsErrors.Invalid("Vitals: at least one reading, each within a human range; blood pressure needs both numbers.");
        }

        return new Vitals
        {
            VisitId = visitId, TakenAt = at, TakenBy = by, TemperatureC = temperatureC, Pulse = pulse, Systolic = systolic, Diastolic = diastolic,
            RespiratoryRate = respiratoryRate, SpO2 = spO2, WeightKg = weightKg, HeightCm = heightCm,
        };
    }
}

public enum NoteKind
{
    Complaint = 1,
    History = 2,
    Examination = 3,
    Plan = 4,
    Progress = 5,
    Discharge = 6,
}

/// <summary>A clinical note; kept as written (a correction is a new note).</summary>
public sealed class ClinicalNote : AuditableEntity
{
    private ClinicalNote() { } // EF Core

    public ClinicalNote(Guid visitId, NoteKind kind, string text, string by, DateTimeOffset at) => (VisitId, Kind, Text, WrittenBy, WrittenAt) = (visitId, kind, text, by, at);

    public Guid VisitId { get; private set; }

    public NoteKind Kind { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public string WrittenBy { get; private set; } = string.Empty;

    public DateTimeOffset WrittenAt { get; private set; }
}

/// <summary>A diagnosis (ICD-10 code) of the visit; one primary.</summary>
public sealed class Diagnosis : AuditableEntity
{
    private Diagnosis() { } // EF Core

    public Diagnosis(Guid visitId, string icd10Code, string description, bool primary, string by) =>
        (VisitId, Icd10Code, Description, IsPrimary, DiagnosedBy) = (visitId, icd10Code, description, primary, by);

    public Guid VisitId { get; private set; }

    public string Icd10Code { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    public bool IsPrimary { get; private set; }

    public string DiagnosedBy { get; private set; } = string.Empty;

    public void NotPrimary() => IsPrimary = false;

    public static bool ValidIcd10(string code) =>
        code.Length is >= 3 and <= 8 && char.IsAsciiLetterUpper(code[0]) && char.IsAsciiDigit(code[1]) && code.Skip(2).All(c => char.IsAsciiLetterOrDigit(c) || c == '.');
}

public enum OrderStatus
{
    Ordered = 1,
    Resulted = 2,
    Verified = 3,
    Dispensed = 4,
    Done = 5,
    Cancelled = 6,
}

/// <summary>
/// An order on the visit for a service: lab and imaging get a result (then verified), pharmacy is dispensed from stock,
/// the rest is done. Charged when ordered (pharmacy when dispensed); cancelling an unbilled order removes its charge.
/// </summary>
public sealed class ClinicalOrder : AuditableEntity
{
    private ClinicalOrder() { } // EF Core

    public ClinicalOrder(Guid visitId, Guid serviceId, Department department, decimal quantity, string? instructions, string by, DateTimeOffset at) =>
        (VisitId, ServiceId, Department, Quantity, Instructions, OrderedBy, OrderedAt, Status) = (visitId, serviceId, department, quantity, HmsErrors.Opt(instructions), by, at, OrderStatus.Ordered);

    public Guid VisitId { get; private set; }

    public Guid ServiceId { get; private set; }

    public Department Department { get; private set; }

    public decimal Quantity { get; private set; }

    public string? Instructions { get; private set; }

    public string OrderedBy { get; private set; } = string.Empty;

    public DateTimeOffset OrderedAt { get; private set; }

    public OrderStatus Status { get; private set; }

    public string? Result { get; private set; }

    public bool? Abnormal { get; private set; }

    public string? ResultBy { get; private set; }

    public DateTimeOffset? ResultAt { get; private set; }

    public string? VerifiedBy { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public string? StockDocument { get; private set; }

    public bool NeedsResult => Department is Department.Laboratory or Department.Imaging;

    public SharedKernel.Result Record(string? result, bool abnormal, string by, DateTimeOffset at)
    {
        if (!NeedsResult || Status is not (OrderStatus.Ordered or OrderStatus.Resulted))
        {
            return HmsErrors.Rule("order_state", "Only lab and imaging orders not yet verified take a result.");
        }

        if (!HmsErrors.Text(result, 4000))
        {
            return HmsErrors.Invalid("Result: 1 to 4000 characters.");
        }

        (Status, Result, Abnormal, ResultBy, ResultAt) = (OrderStatus.Resulted, result!.Trim(), abnormal, by, at);
        return SharedKernel.Result.Success();
    }

    /// <summary>A second person confirms the result before the clinician acts on it.</summary>
    public SharedKernel.Result Verify(string by, DateTimeOffset at)
    {
        if (Status != OrderStatus.Resulted)
        {
            return HmsErrors.Rule("order_state", "Only a resulted order can be verified.");
        }

        if (string.Equals(by, ResultBy, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Forbidden("hms.same_person", "The result must be verified by someone other than who entered it.");
        }

        (Status, VerifiedBy, VerifiedAt) = (OrderStatus.Verified, by, at);
        return SharedKernel.Result.Success();
    }

    public SharedKernel.Result Dispensed(string stockDocument, string by, DateTimeOffset at)
    {
        if (Department != Department.Pharmacy || Status != OrderStatus.Ordered)
        {
            return HmsErrors.Rule("order_state", "Only an open pharmacy order can be dispensed.");
        }

        (Status, StockDocument, ResultBy, ResultAt) = (OrderStatus.Dispensed, stockDocument, by, at);
        return SharedKernel.Result.Success();
    }

    public SharedKernel.Result Done(string by, DateTimeOffset at)
    {
        if (NeedsResult || Department == Department.Pharmacy || Status != OrderStatus.Ordered)
        {
            return HmsErrors.Rule("order_state", "Lab, imaging and pharmacy orders finish through results or dispensing.");
        }

        (Status, ResultBy, ResultAt) = (OrderStatus.Done, by, at);
        return SharedKernel.Result.Success();
    }

    public SharedKernel.Result Cancel()
    {
        if (Status != OrderStatus.Ordered)
        {
            return HmsErrors.Rule("order_state", "Only an order not yet worked on can be cancelled.");
        }

        Status = OrderStatus.Cancelled;
        return SharedKernel.Result.Success();
    }
}

/// <summary>A line on the visit's bill, split between the payer and the patient when charged.</summary>
public sealed class Charge : AuditableEntity
{
    private Charge() { } // EF Core

    public Charge(Guid visitId, Guid serviceId, Guid? orderId, string description, string incomeAccountCode, Department department, decimal quantity, decimal unitPrice,
        decimal payerShare, DateOnly chargedOn) =>
        (VisitId, ServiceId, OrderId, Description, IncomeAccountCode, Department, Quantity, UnitPrice, PayerShare, ChargedOn) =
        (visitId, serviceId, orderId, description, incomeAccountCode, department, quantity, unitPrice, payerShare, chargedOn);

    public Guid VisitId { get; private set; }

    public Guid ServiceId { get; private set; }

    public Guid? OrderId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string IncomeAccountCode { get; private set; } = string.Empty;

    public Department Department { get; private set; }

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal PayerShare { get; private set; }

    public DateOnly ChargedOn { get; private set; }

    public decimal Amount => decimal.Round(Quantity * UnitPrice, 2, MidpointRounding.AwayFromZero);

    public decimal PatientShare => Amount - PayerShare;
}

public enum BillParty
{
    Patient = 1,
    Payer = 2,
}

public enum ClaimStatus
{
    NotAClaim = 0,
    Pending = 1,
    Submitted = 2,
}

/// <summary>An AR invoice raised when the visit was billed: the patient's share, or the payer's share (a claim).</summary>
public sealed class VisitInvoice : AuditableEntity
{
    private VisitInvoice() { } // EF Core

    public VisitInvoice(Guid visitId, BillParty party, string payerCode, string invoiceNumber, decimal amount, DateOnly billedOn) =>
        (VisitId, Party, PayerCode, InvoiceNumber, Amount, BilledOn, ClaimStatus) = (visitId, party, payerCode, invoiceNumber, amount, billedOn, party == BillParty.Payer ? ClaimStatus.Pending : ClaimStatus.NotAClaim);

    public Guid VisitId { get; private set; }

    public BillParty Party { get; private set; }

    public string PayerCode { get; private set; } = string.Empty;

    public string InvoiceNumber { get; private set; } = string.Empty;

    public decimal Amount { get; private set; }

    public DateOnly BilledOn { get; private set; }

    public ClaimStatus ClaimStatus { get; private set; }

    public string? ClaimBatch { get; private set; }

    public DateOnly? SubmittedOn { get; private set; }

    /// <summary>Set when the visit was reopened because finance rejected this invoice; it then no longer counts.</summary>
    public DateOnly? RejectedOn { get; private set; }

    public void Reject(DateOnly on) => RejectedOn = on;

    public void Submit(string batch, DateOnly on) => (ClaimStatus, ClaimBatch, SubmittedOn) = (ClaimStatus.Submitted, batch, on);
}

/// <summary>What the payer covers of a service: its own rate (or the cash price), nothing if excluded, less the co-pay.</summary>
public static class Pricing
{
    public static (decimal UnitPrice, decimal PayerShare) Price(MedicalService service, Payer payer, decimal quantity)
    {
        var own = service.Prices.FirstOrDefault(p => p.PayerCode == payer.Code);
        var unit = own?.Price ?? service.Price;
        var amount = decimal.Round(quantity * unit, 2, MidpointRounding.AwayFromZero);
        if (payer.Kind == PayerKind.Cash || own is { Excluded: true })
        {
            return (unit, 0);
        }

        return (unit, amount - decimal.Round(amount * payer.CoPayPercent / 100, 2, MidpointRounding.AwayFromZero));
    }
}
