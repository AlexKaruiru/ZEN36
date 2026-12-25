using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Healthcare.Domain;

public static class HmsErrors
{
    public static Error Invalid(string message) => Error.Validation("hms.invalid", message);

    public static Error NotFound(string what, string key) => Error.NotFound("hms.not_found", $"{what} '{key}' was not found.");

    public static Error Exists(string what, string key) => Error.Conflict("hms.exists", $"{what} '{key}' already exists.");

    public static Error VisitClosed(string visitNo) => Error.Rule("hms.visit_closed", $"Visit {visitNo} is closed.");

    public static Error Rule(string code, string message) => Error.Rule($"hms.{code}", message);

    public static readonly Error BillingNotConfigured = Error.Rule("hms.billing_not_configured", "Set Healthcare:CurrencyCode and Healthcare:ReceivableAccountCode before billing.");

    internal static Result Code(string? value, int max, string what, out string normalized)
    {
        normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
        return normalized.Length is 0 || normalized.Length > max || normalized.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '/' or '_' or '.'))
            ? Invalid($"{what}: 1 to {max} letters, digits, '-', '/', '_' or '.'.")
            : Result.Success();
    }

    internal static bool Text(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

    internal static bool Money(decimal value) => value >= 0 && decimal.Round(value, 2) == value;

    internal static string? Opt(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public enum PayerKind
{
    Cash = 1,
    Insurer = 2,
    Scheme = 3,
    Corporate = 4,
}

/// <summary>Who pays a visit: cash (the patient), an insurer, a government scheme (SHA) or a corporate. Non-cash payers are billed through their own AR customer.</summary>
public sealed class Payer : AuditableEntity
{
    private Payer() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public PayerKind Kind { get; private set; }

    /// <summary>Share the patient pays of what the payer covers (0-100).</summary>
    public decimal CoPayPercent { get; private set; }

    /// <summary>Bills to this payer need a pre-authorisation number on the visit.</summary>
    public bool RequiresPreAuth { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Result<Payer> Create(string? code, string? name, PayerKind kind, decimal coPayPercent, bool requiresPreAuth)
    {
        if (HmsErrors.Code(code, 20, "Payer code", out var c).IsFailure || !HmsErrors.Text(name, 200) || !Enum.IsDefined(kind)
            || coPayPercent is < 0 or > 100 || decimal.Round(coPayPercent, 2) != coPayPercent || kind == PayerKind.Cash && (coPayPercent != 0 || requiresPreAuth))
        {
            return HmsErrors.Invalid("Payer: code, name, kind and a co-pay 0-100% (cash: no co-pay or pre-authorisation).");
        }

        return new Payer { Code = c, Name = name!.Trim(), Kind = kind, CoPayPercent = coPayPercent, RequiresPreAuth = requiresPreAuth };
    }

    /// <summary>Bills already raised keep the share they were charged with.</summary>
    public Result Update(string? name, decimal coPayPercent, bool requiresPreAuth, bool isActive)
    {
        if (!HmsErrors.Text(name, 200) || coPayPercent is < 0 or > 100 || decimal.Round(coPayPercent, 2) != coPayPercent
            || Kind == PayerKind.Cash && (coPayPercent != 0 || requiresPreAuth || !isActive))
        {
            return HmsErrors.Invalid("Payer: a name and a co-pay 0-100% (cash: no co-pay or pre-authorisation, and always in use).");
        }

        (Name, CoPayPercent, RequiresPreAuth, IsActive) = (name!.Trim(), coPayPercent, requiresPreAuth, isActive);
        return Result.Success();
    }
}

public enum Department
{
    Consultation = 1,
    Laboratory = 2,
    Imaging = 3,
    Pharmacy = 4,
    Ward = 5,
    Procedure = 6,
    Other = 7,
}

/// <summary>A billable service or drug on the price list. Pharmacy services name the inventory item dispensed.</summary>
public sealed class MedicalService : AuditableEntity
{
    private readonly List<PayerPrice> prices = [];

    private MedicalService() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public Department Department { get; private set; }

    public string IncomeAccountCode { get; private set; } = string.Empty;

    public decimal Price { get; private set; }

    public string? ItemCode { get; private set; }

    public bool IsActive { get; private set; } = true;

    public IReadOnlyList<PayerPrice> Prices => prices;

    public static Result<MedicalService> Create(string? code, string? name, Department department, string? incomeAccountCode, decimal price, string? itemCode)
    {
        if (HmsErrors.Code(code, 30, "Service code", out var c).IsFailure || !HmsErrors.Text(name, 200) || !Enum.IsDefined(department)
            || !HmsErrors.Text(incomeAccountCode, 20) || !HmsErrors.Money(price) || (department == Department.Pharmacy) != !string.IsNullOrWhiteSpace(itemCode) || itemCode?.Trim().Length > 30)
        {
            return HmsErrors.Invalid("Service: code, name, department, income account and a price (2 decimals); pharmacy services (and only they) name an inventory item.");
        }

        return new MedicalService
        {
            Code = c, Name = name!.Trim(), Department = department, IncomeAccountCode = incomeAccountCode!.Trim(), Price = price,
            ItemCode = HmsErrors.Opt(itemCode)?.ToUpperInvariant(),
        };
    }

    /// <summary>What was charged already stays on the account it was charged to. No account given: it stays as it is.</summary>
    public Result Update(string? name, decimal price, bool isActive, string? incomeAccountCode)
    {
        if (!HmsErrors.Text(name, 200) || !HmsErrors.Money(price) || incomeAccountCode?.Trim().Length > 20)
        {
            return HmsErrors.Invalid("Service: a name and a price (2 decimals).");
        }

        (Name, Price, IsActive, IncomeAccountCode) = (name!.Trim(), price, isActive, HmsErrors.Opt(incomeAccountCode) ?? IncomeAccountCode);
        return Result.Success();
    }

    /// <summary>A payer's own rate for this service, or that the payer does not cover it (the patient pays the cash price).</summary>
    public Result SetPayerPrice(string payerCode, decimal? price, bool excluded)
    {
        if (price is { } p && !HmsErrors.Money(p) || excluded == price.HasValue)
        {
            return HmsErrors.Invalid("Payer price: either a price (2 decimals) or excluded.");
        }

        prices.RemoveAll(x => x.PayerCode == payerCode);
        prices.Add(new PayerPrice(Id, payerCode, price, excluded));
        return Result.Success();
    }

    public void RemovePayerPrice(string payerCode) => prices.RemoveAll(x => x.PayerCode == payerCode);
}

public sealed class PayerPrice : Entity
{
    private PayerPrice() { } // EF Core

    internal PayerPrice(Guid serviceId, string payerCode, decimal? price, bool excluded) => (ServiceId, PayerCode, Price, Excluded) = (serviceId, payerCode, price, excluded);

    public Guid ServiceId { get; private set; }

    public string PayerCode { get; private set; } = string.Empty;

    public decimal? Price { get; private set; }

    public bool Excluded { get; private set; }
}

/// <summary>A ward with numbered beds 1..BedCount and a daily bed charge (a Ward department service).</summary>
public sealed class Ward : AuditableEntity
{
    private Ward() { } // EF Core

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public string? Gender { get; private set; }

    public int BedCount { get; private set; }

    public string BedServiceCode { get; private set; } = string.Empty;

    public string? Branch { get; private set; }

    public static Result<Ward> Create(string? code, string? name, string? gender, int bedCount, string bedServiceCode, string? branch)
    {
        var g = HmsErrors.Opt(gender)?.ToUpperInvariant();
        if (HmsErrors.Code(code, 20, "Ward code", out var c).IsFailure || !HmsErrors.Text(name, 100) || g is not (null or "M" or "F") || bedCount is < 1 or > 500)
        {
            return HmsErrors.Invalid("Ward: code, name, gender M/F or none, 1-500 beds.");
        }

        return new Ward { Code = c, Name = name!.Trim(), Gender = g, BedCount = bedCount, BedServiceCode = bedServiceCode, Branch = HmsErrors.Opt(branch) };
    }

    /// <param name="highestTaken">Number of the highest bed somebody lies in; the ward keeps at least that many.</param>
    public Result Update(string? name, int bedCount, string bedServiceCode, int highestTaken)
    {
        if (!HmsErrors.Text(name, 100) || bedCount is < 1 or > 500)
        {
            return HmsErrors.Invalid("Ward: a name and 1-500 beds.");
        }

        if (bedCount < highestTaken)
        {
            return HmsErrors.Rule("bed_in_use", $"Somebody is in bed {highestTaken} of ward {Code}: move them first.");
        }

        (Name, BedCount, BedServiceCode) = (name!.Trim(), bedCount, bedServiceCode);
        return Result.Success();
    }
}

public enum PatientStatus
{
    Active = 1,
    Deceased = 2,
}

/// <summary>A registered patient; the patient number is the hospital ID. Cash bills go to the patient's own AR customer.</summary>
public sealed class Patient : AuditableEntity
{
    private readonly List<PatientCover> covers = [];

    private Patient() { } // EF Core

    public string PatientNo { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    public string Gender { get; private set; } = string.Empty;

    public DateOnly? DateOfBirth { get; private set; }

    public string? NationalId { get; private set; }

    public string? Phone { get; private set; }

    public string? NextOfKinName { get; private set; }

    public string? NextOfKinPhone { get; private set; }

    public string CustomerCode { get; private set; } = string.Empty;

    public PatientStatus Status { get; private set; } = PatientStatus.Active;

    public DateOnly? DiedOn { get; private set; }

    public IReadOnlyList<PatientCover> Covers => covers;

    public string FullName => $"{FirstName} {LastName}";

    public static Result<Patient> Register(string? patientNo, string? firstName, string? lastName, string? gender, DateOnly? dateOfBirth, string? nationalId,
        string? phone, string? nextOfKinName, string? nextOfKinPhone, string customerPrefix)
    {
        var g = (gender ?? string.Empty).Trim().ToUpperInvariant();
        if (HmsErrors.Code(patientNo, 20, "Patient number", out var no).IsFailure || !HmsErrors.Text(firstName, 100) || !HmsErrors.Text(lastName, 100) || g is not ("M" or "F")
            || nationalId?.Trim().Length > 30 || phone?.Trim().Length > 30 || nextOfKinName?.Trim().Length > 200 || nextOfKinPhone?.Trim().Length > 30)
        {
            return HmsErrors.Invalid("Patient: number, first and last name, gender M/F; ID and phones up to 30 characters.");
        }

        return new Patient
        {
            PatientNo = no, FirstName = firstName!.Trim(), LastName = lastName!.Trim(), Gender = g, DateOfBirth = dateOfBirth, NationalId = HmsErrors.Opt(nationalId),
            Phone = HmsErrors.Opt(phone), NextOfKinName = HmsErrors.Opt(nextOfKinName), NextOfKinPhone = HmsErrors.Opt(nextOfKinPhone), CustomerCode = customerPrefix + no,
        };
    }

    /// <summary>Corrects the details; the number and the AR customer stay.</summary>
    public Result Update(string? firstName, string? lastName, string? gender, DateOnly? dateOfBirth, string? nationalId, string? phone, string? nextOfKinName, string? nextOfKinPhone)
    {
        var checkedDetails = Register(PatientNo, firstName, lastName, gender, dateOfBirth, nationalId, phone, nextOfKinName, nextOfKinPhone, string.Empty);
        if (checkedDetails.IsFailure)
        {
            return checkedDetails.Error;
        }

        var p = checkedDetails.Value;
        (FirstName, LastName, Gender, DateOfBirth, NationalId, Phone, NextOfKinName, NextOfKinPhone) =
            (p.FirstName, p.LastName, p.Gender, p.DateOfBirth, p.NationalId, p.Phone, p.NextOfKinName, p.NextOfKinPhone);
        return Result.Success();
    }

    public Result SetCover(string payerCode, string? memberNo, DateOnly? validTo)
    {
        if (!HmsErrors.Text(memberNo, 50))
        {
            return HmsErrors.Invalid("Cover: the member number (up to 50 characters).");
        }

        covers.RemoveAll(c => c.PayerCode == payerCode);
        covers.Add(new PatientCover(Id, payerCode, memberNo!.Trim(), validTo));
        return Result.Success();
    }

    public void Died(DateOnly on) => (Status, DiedOn) = (PatientStatus.Deceased, on);
}

public sealed class PatientCover : Entity
{
    private PatientCover() { } // EF Core

    internal PatientCover(Guid patientId, string payerCode, string memberNo, DateOnly? validTo) => (PatientId, PayerCode, MemberNo, ValidTo) = (patientId, payerCode, memberNo, validTo);

    public Guid PatientId { get; private set; }

    public string PayerCode { get; private set; } = string.Empty;

    public string MemberNo { get; private set; } = string.Empty;

    public DateOnly? ValidTo { get; private set; }
}

public enum AppointmentStatus
{
    Booked = 1,
    Arrived = 2,
    Cancelled = 3,
    NoShow = 4,
}

/// <summary>A booked slot with a clinician; arriving opens the visit.</summary>
public sealed class Appointment : AuditableEntity
{
    private Appointment() { } // EF Core

    public Appointment(Guid patientId, string clinician, DateTimeOffset startsAt, int minutes, string? reason, string? branch) =>
        (PatientId, Clinician, StartsAt, Minutes, Reason, Branch, Status) = (patientId, clinician, startsAt, minutes, reason, branch, AppointmentStatus.Booked);

    public Guid PatientId { get; private set; }

    public string Clinician { get; private set; } = string.Empty;

    public DateTimeOffset StartsAt { get; private set; }

    public int Minutes { get; private set; }

    public string? Reason { get; private set; }

    public string? Branch { get; private set; }

    public AppointmentStatus Status { get; private set; }

    public string? VisitNo { get; private set; }

    public DateTimeOffset EndsAt => StartsAt.AddMinutes(Minutes);

    public void Arrived(string visitNo) => (Status, VisitNo) = (AppointmentStatus.Arrived, visitNo);

    public void Close(AppointmentStatus status) => Status = status;
}
