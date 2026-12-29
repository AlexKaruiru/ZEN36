using System.Linq.Expressions;
using Zen36.Modules.Healthcare.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.Healthcare.Application;

public interface IHospitalRepository
{
    Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
        where T : Entity;

    /// <summary>The latest created first.</summary>
    Task<List<T>> NewestAsync<T>(Expression<Func<T, bool>>? where, int take, CancellationToken cancellationToken)
        where T : AuditableEntity;

    void Add<T>(T entity)
        where T : Entity;

    void Remove<T>(T entity)
        where T : Entity;
}

public interface IHospitalUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>False on a unique-key clash (nothing saved).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}

// Setup
public sealed record CreatePayerRequest(string Code, string Name, PayerKind Kind, decimal CoPayPercent = 0, bool RequiresPreAuth = false);

public sealed record PayerDto(string Code, string Name, PayerKind Kind, decimal CoPayPercent, bool RequiresPreAuth, bool IsActive, string? CustomerCode);

public sealed record CreateServiceRequest(string Code, string Name, Department Department, string IncomeAccountCode, decimal Price, string? ItemCode = null);

public sealed record UpdateServiceRequest(string Name, decimal Price, bool IsActive, string? IncomeAccountCode = null);

public sealed record SetPayerPriceRequest(string PayerCode, decimal? Price, bool Excluded = false);

public sealed record PayerPriceDto(string PayerCode, decimal? Price, bool Excluded);

public sealed record ServiceDto(string Code, string Name, Department Department, string IncomeAccountCode, decimal Price, string? ItemCode, bool IsActive, IReadOnlyList<PayerPriceDto> PayerPrices);

public sealed record CreateWardRequest(string Code, string Name, string? Gender, int BedCount, string BedServiceCode, string? Branch = null);

public sealed record WardDto(string Code, string Name, string? Gender, int BedCount, int Occupied, int Free, string BedServiceCode, string? Branch);

// Patients and appointments
public sealed record RegisterPatientRequest(string? PatientNo, string FirstName, string LastName, string Gender, DateOnly? DateOfBirth = null, string? NationalId = null,
    string? Phone = null, string? NextOfKinName = null, string? NextOfKinPhone = null);

public sealed record SetCoverRequest(string PayerCode, string MemberNo, DateOnly? ValidTo = null);

public sealed record CoverDto(string PayerCode, string MemberNo, DateOnly? ValidTo);

public sealed record PatientDto(string PatientNo, string FirstName, string LastName, string Name, string Gender, DateOnly? DateOfBirth, string? NationalId, string? Phone, string? NextOfKinName, string? NextOfKinPhone,
    string CustomerCode, PatientStatus Status, DateOnly? DiedOn, IReadOnlyList<CoverDto> Covers, string? OpenVisitNo);

public sealed record BookAppointmentRequest(string PatientNo, string Clinician, DateTimeOffset StartsAt, int Minutes, string? Reason = null, string? Branch = null);

public sealed record AppointmentDto(Guid Id, string PatientNo, string PatientName, string Clinician, DateTimeOffset StartsAt, int Minutes, string? Reason, string? Branch,
    AppointmentStatus Status, string? VisitNo);

// Visits and clinical work
public sealed record OpenVisitRequest(string PatientNo, string? PayerCode = null, string? Branch = null, string? PreAuthNo = null);

public sealed record VitalsRequest(decimal? TemperatureC = null, int? Pulse = null, int? Systolic = null, int? Diastolic = null, int? RespiratoryRate = null, int? SpO2 = null,
    decimal? WeightKg = null, decimal? HeightCm = null);

public sealed record VitalsDto(DateTimeOffset TakenAt, string TakenBy, decimal? TemperatureC, int? Pulse, int? Systolic, int? Diastolic, int? RespiratoryRate, int? SpO2,
    decimal? WeightKg, decimal? HeightCm, decimal? Bmi);

public sealed record NoteRequest(NoteKind Kind, string Text);

public sealed record NoteDto(NoteKind Kind, string Text, string WrittenBy, DateTimeOffset WrittenAt);

public sealed record DiagnosisRequest(string Icd10Code, string Description, bool Primary = false);

public sealed record DiagnosisDto(string Icd10Code, string Description, bool Primary, string DiagnosedBy);

public sealed record OrderRequest(string ServiceCode, decimal Quantity = 1, string? Instructions = null);

public sealed record ResultRequest(string Result, bool Abnormal = false);

public sealed record OrderDto(Guid Id, string ServiceCode, string ServiceName, Department Department, decimal Quantity, string? Instructions, OrderStatus Status, string OrderedBy,
    DateTimeOffset OrderedAt, string? Result, bool? Abnormal, string? ResultBy, string? VerifiedBy);

public sealed record ChargeDto(string Description, Department Department, decimal Quantity, decimal UnitPrice, decimal Amount, decimal PayerShare, decimal PatientShare, DateOnly ChargedOn);

public sealed record AdmitRequest(string WardCode, string? BedNo = null);

public sealed record VisitDto(string VisitNo, string PatientNo, string PatientName, VisitType Type, VisitStage Stage, string PayerCode, string? MemberNo, string? PreAuthNo, string? Branch,
    DateTimeOffset StartedAt, string? WardCode, string? BedNo, DateTimeOffset? AdmittedAt, DateTimeOffset? DischargedAt, DateTimeOffset? ClosedAt,
    IReadOnlyList<VitalsDto> Vitals, IReadOnlyList<NoteDto> Notes, IReadOnlyList<DiagnosisDto> Diagnoses, IReadOnlyList<OrderDto> Orders, IReadOnlyList<ChargeDto> Charges,
    decimal Total, decimal PayerTotal, decimal PatientTotal, int PendingOrders);

public sealed record QueueEntryDto(string VisitNo, string PatientNo, string PatientName, string Gender, VisitStage Stage, string PayerCode, DateTimeOffset StartedAt, int PendingOrders, bool InBed);

public sealed record WorklistEntryDto(Guid OrderId, string VisitNo, string PatientNo, string PatientName, string ServiceCode, string ServiceName, decimal Quantity, string? Instructions,
    OrderStatus Status, DateTimeOffset OrderedAt, string? Result, bool? Abnormal, string? ResultBy);

// Billing and claims
/// <summary>What finance decided about an invoice.</summary>
public enum InvoiceState
{
    Waiting,
    Approved,
    Rejected,
}

public sealed record VisitInvoiceDto(BillParty Party, string PayerCode, string InvoiceNumber, decimal Amount, DateOnly BilledOn, ClaimStatus ClaimStatus, string? ClaimBatch, InvoiceState State);

public sealed record BillDto(string VisitNo, decimal Total, decimal PayerTotal, decimal PatientTotal, IReadOnlyList<VisitInvoiceDto> Invoices);

public sealed record SubmitClaimsRequest(string PayerCode, int Year, int Month, string Batch);

public sealed record ClaimDto(string PayerCode, string VisitNo, string PatientNo, string PatientName, string? MemberNo, string? PreAuthNo, string InvoiceNumber, decimal Amount,
    DateOnly BilledOn, ClaimStatus Status, string? Batch, DateOnly? SubmittedOn);

public sealed record ClaimSubmissionDto(string Batch, int Claims, decimal Amount);
