using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Zen36.Infrastructure.Common.Api;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Healthcare.Application;
using Zen36.Modules.Healthcare.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Healthcare.Api;

public abstract class HmsControllerBase : ApiControllerBase
{
    protected ActionResult<T> Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : ToProblem(result.Error);

    protected ActionResult<T> Created<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : ToProblem(result.Error);
}

/// <summary>Payers (cash, insurers, schemes, corporates), the price list with payer rates, and wards.</summary>
[Route("hms")]
public sealed class HospitalSetupController(HospitalSetupService setup, HospitalDeskService desk) : HmsControllerBase
{
    /// <summary>Lists to choose from, for people who may not open the screens they come from. Each only for who needs it.</summary>
    [HttpGet("choices")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<HospitalChoicesDto>> Choices(CancellationToken ct) => Ok(await desk.ChoicesAsync(ct));

    [HttpPut("payers/{code}")]
    [RequirePermission("hms.setup.manage")]
    public async Task<ActionResult<PayerDto>> UpdatePayer(string code, UpdatePayerRequest request, CancellationToken ct) => Respond(await setup.UpdatePayerAsync(code, request, ct));

    [HttpPut("wards/{code}")]
    [RequirePermission("hms.setup.manage")]
    public async Task<ActionResult<WardDto>> UpdateWard(string code, UpdateWardRequest request, CancellationToken ct) => Respond(await setup.UpdateWardAsync(code, request, ct));

    /// <summary>Who is in which bed now.</summary>
    [HttpGet("wards/patients")]
    [RequirePermission("hms.wards", "hms.clinical")]
    public async Task<ActionResult<IReadOnlyList<InpatientDto>>> Inpatients(CancellationToken ct) => Ok(await desk.InpatientsAsync(ct));

    [HttpGet("payers")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<IReadOnlyList<PayerDto>>> Payers(CancellationToken ct) => Ok(await setup.ListPayersAsync(ct));

    [HttpPost("payers")]
    [RequirePermission("hms.setup.manage")]
    public async Task<ActionResult<PayerDto>> CreatePayer(CreatePayerRequest request, CancellationToken ct) => Created(await setup.CreatePayerAsync(request, ct));

    [HttpGet("services")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<IReadOnlyList<ServiceDto>>> Services([FromQuery] Department? department, CancellationToken ct) => Ok(await setup.ListServicesAsync(department, ct));

    [HttpPost("services")]
    [RequirePermission("hms.setup.manage")]
    public async Task<ActionResult<ServiceDto>> CreateService(CreateServiceRequest request, CancellationToken ct) => Created(await setup.CreateServiceAsync(request, ct));

    [HttpPut("services/{code}")]
    [RequirePermission("hms.setup.manage")]
    public async Task<ActionResult<ServiceDto>> UpdateService(string code, UpdateServiceRequest request, CancellationToken ct) => Respond(await setup.UpdateServiceAsync(code, request, ct));

    /// <summary>A payer's own rate for the service, or excluded (the patient pays); price null and not excluded removes it.</summary>
    [HttpPut("services/{code}/payer-price")]
    [RequirePermission("hms.setup.manage")]
    public async Task<ActionResult<ServiceDto>> SetPayerPrice(string code, SetPayerPriceRequest request, CancellationToken ct) => Respond(await setup.SetPayerPriceAsync(code, request, ct));

    [HttpGet("wards")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<IReadOnlyList<WardDto>>> Wards(CancellationToken ct) => Ok(await setup.ListWardsAsync(ct));

    [HttpPost("wards")]
    [RequirePermission("hms.setup.manage")]
    public async Task<ActionResult<WardDto>> CreateWard(CreateWardRequest request, CancellationToken ct) => Created(await setup.CreateWardAsync(request, ct));
}

[Route("hms/patients")]
public sealed class PatientsController(CareService care, HospitalDeskService desk) : HmsControllerBase
{
    [HttpGet]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<IReadOnlyList<PatientDto>>> Search([FromQuery] string? q, CancellationToken ct) => Ok(await care.SearchPatientsAsync(q ?? string.Empty, ct));

    [HttpPost]
    [RequirePermission("hms.patients.manage")]
    public async Task<ActionResult<PatientDto>> Register(RegisterPatientRequest request, CancellationToken ct) => Created(await care.RegisterPatientAsync(request, ct));

    [HttpGet("{patientNo}")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<PatientDto>> Get(string patientNo, CancellationToken ct) => Respond(await care.GetPatientAsync(patientNo, ct));

    [HttpPut("{patientNo}")]
    [RequirePermission("hms.patients.manage")]
    public async Task<ActionResult<PatientDto>> Update(string patientNo, UpdatePatientRequest request, CancellationToken ct) => Respond(await care.UpdatePatientAsync(patientNo, request, ct));

    /// <summary>Every visit, the latest first; the diagnosis only for clinicians.</summary>
    [HttpGet("{patientNo}/visits")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<IReadOnlyList<PatientVisitDto>>> Visits(string patientNo, CancellationToken ct) => Respond(await desk.VisitsOfAsync(patientNo, ct));

    [HttpPut("{patientNo}/cover")]
    [RequirePermission("hms.patients.manage")]
    public async Task<ActionResult<PatientDto>> Cover(string patientNo, SetCoverRequest request, CancellationToken ct) => Respond(await care.SetCoverAsync(patientNo, request, ct));

    [HttpPost("{patientNo}/death")]
    [RequirePermission("hms.patients.manage")]
    public async Task<ActionResult<PatientDto>> Death(string patientNo, [FromQuery] DateOnly on, CancellationToken ct) => Respond(await care.RecordDeathAsync(patientNo, on, ct));
}

[Route("hms/appointments")]
public sealed class AppointmentsController(CareService care) : HmsControllerBase
{
    [HttpGet]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<List<AppointmentDto>>> List([FromQuery] DateOnly date, [FromQuery] DateOnly? to, [FromQuery] string? clinician, CancellationToken ct) =>
        Respond(await care.AppointmentsAsync(date, to, clinician, ct));

    [HttpPost]
    [RequirePermission("hms.appointments")]
    public async Task<ActionResult<AppointmentDto>> Book(BookAppointmentRequest request, CancellationToken ct) => Created(await care.BookAsync(request, ct));

    /// <summary>The patient arrived: opens (or joins) their visit.</summary>
    [HttpPost("{id:guid}/arrive")]
    [RequirePermission("hms.patients.manage")]
    public async Task<ActionResult<AppointmentDto>> Arrive(Guid id, [FromQuery] string? payer, CancellationToken ct) => Respond(await care.ArriveAsync(id, payer, ct));

    [HttpPost("{id:guid}/cancel")]
    [RequirePermission("hms.appointments")]
    public async Task<ActionResult<AppointmentDto>> Cancel(Guid id, [FromQuery] bool noShow, CancellationToken ct) => Respond(await care.CloseAppointmentAsync(id, noShow, ct));
}

/// <summary>Visits: the queue, triage, clinical record, orders, admission and billing.</summary>
[Route("hms/visits")]
public sealed class VisitsController(CareService care, HospitalBillingService billing, HospitalDeskService desk) : HmsControllerBase
{
    [HttpPost]
    [RequirePermission("hms.patients.manage")]
    public async Task<ActionResult<VisitDto>> Open(OpenVisitRequest request, CancellationToken ct) => Created(await care.OpenVisitAsync(request, ct));

    [HttpGet("queue")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<IReadOnlyList<QueueEntryDto>>> Queue([FromQuery] VisitStage? stage, CancellationToken ct) => Ok(await care.QueueAsync(stage, ct));

    /// <summary>Visits billed (closed) from..to.</summary>
    [HttpGet("billed")]
    [RequirePermission("hms.billing")]
    public async Task<ActionResult<IReadOnlyList<BilledVisitDto>>> Billed([FromQuery] DateOnly from, [FromQuery] DateOnly to, CancellationToken ct) => Ok(await desk.BilledAsync(from, to, ct));

    /// <summary>The visit; the medical record in it only for clinicians, charges also for billing.</summary>
    [HttpGet("{visitNo}")]
    [RequirePermission("hms.patients.view")]
    public async Task<ActionResult<VisitDto>> Get(string visitNo, CancellationToken ct) => Respond(await care.GetVisitAsync(visitNo, ct));

    [HttpPost("{visitNo}/stage")]
    [RequirePermission("hms.patients.manage", "hms.triage", "hms.clinical", "hms.lab", "hms.pharmacy", "hms.wards", "hms.billing")]
    public async Task<ActionResult<VisitDto>> Move(string visitNo, [FromQuery] VisitStage stage, CancellationToken ct) => Respond(await care.MoveAsync(visitNo, stage, ct));

    [HttpPut("{visitNo}/pre-auth")]
    [RequirePermission("hms.billing")]
    public async Task<ActionResult<VisitDto>> PreAuth(string visitNo, [FromQuery] string? number, CancellationToken ct) => Respond(await care.SetPreAuthAsync(visitNo, number, ct));

    [HttpPost("{visitNo}/vitals")]
    [RequirePermission("hms.triage")]
    public async Task<ActionResult<VisitDto>> Vitals(string visitNo, VitalsRequest request, CancellationToken ct) => Respond(await care.TakeVitalsAsync(visitNo, request, ct));

    [HttpPost("{visitNo}/notes")]
    [RequirePermission("hms.clinical")]
    public async Task<ActionResult<VisitDto>> Note(string visitNo, NoteRequest request, CancellationToken ct) => Respond(await care.AddNoteAsync(visitNo, request, ct));

    [HttpPost("{visitNo}/diagnoses")]
    [RequirePermission("hms.clinical")]
    public async Task<ActionResult<VisitDto>> Diagnose(string visitNo, DiagnosisRequest request, CancellationToken ct) => Respond(await care.AddDiagnosisAsync(visitNo, request, ct));

    [HttpPost("{visitNo}/orders")]
    [RequirePermission("hms.clinical")]
    public async Task<ActionResult<OrderDto>> Order(string visitNo, OrderRequest request, CancellationToken ct) => Created(await care.OrderAsync(visitNo, request, ct));

    [HttpPost("{visitNo}/admit")]
    [RequirePermission("hms.wards")]
    public async Task<ActionResult<VisitDto>> Admit(string visitNo, AdmitRequest request, CancellationToken ct) => Respond(await care.AdmitAsync(visitNo, request, ct));

    [HttpPost("{visitNo}/discharge")]
    [RequirePermission("hms.wards")]
    public async Task<ActionResult<VisitDto>> Discharge(string visitNo, CancellationToken ct) => Respond(await care.DischargeAsync(visitNo, ct));

    [HttpGet("{visitNo}/bill")]
    [RequirePermission("hms.billing")]
    public async Task<ActionResult<BillDto>> Bill(string visitNo, CancellationToken ct) => Respond(await billing.GetBillAsync(visitNo, ct));

    /// <summary>Invoices the patient's and the payer's shares through AR and closes the visit. Safe to retry.</summary>
    [HttpPost("{visitNo}/bill")]
    [RequirePermission("hms.billing")]
    public async Task<ActionResult<BillDto>> BillNow(string visitNo, CancellationToken ct) => Respond(await billing.BillAsync(visitNo, ct));

    /// <summary>Opens a billed visit again when finance rejected an invoice of it, to correct the charges and bill once more.</summary>
    [HttpPost("{visitNo}/reopen")]
    [RequirePermission("hms.billing")]
    public async Task<ActionResult<BillDto>> Reopen(string visitNo, CancellationToken ct) => Respond(await billing.ReopenAsync(visitNo, ct));
}

/// <summary>Department worklists and order work: lab and imaging results, verification, dispensing, done, cancel.</summary>
[Route("hms/orders")]
public sealed class OrdersController(CareService care) : HmsControllerBase
{
    [HttpGet("worklist")]
    [RequirePermission("hms.lab", "hms.lab.verify", "hms.pharmacy", "hms.clinical")]
    public async Task<ActionResult<IReadOnlyList<WorklistEntryDto>>> Worklist([FromQuery] Department department, CancellationToken ct) => Ok(await care.WorklistAsync(department, ct));

    [HttpPost("{id:guid}/result")]
    [RequirePermission("hms.lab")]
    public async Task<ActionResult<OrderDto>> Result(Guid id, ResultRequest request, CancellationToken ct) => Respond(await care.RecordResultAsync(id, request, ct));

    [HttpPost("{id:guid}/verify")]
    [RequirePermission("hms.lab.verify")]
    public async Task<ActionResult<OrderDto>> Verify(Guid id, CancellationToken ct) => Respond(await care.VerifyAsync(id, ct));

    [HttpPost("{id:guid}/dispense")]
    [RequirePermission("hms.pharmacy")]
    public async Task<ActionResult<OrderDto>> Dispense(Guid id, CancellationToken ct) => Respond(await care.DispenseAsync(id, ct));

    [HttpPost("{id:guid}/done")]
    [RequirePermission("hms.clinical")]
    public async Task<ActionResult<OrderDto>> Done(Guid id, CancellationToken ct) => Respond(await care.DoneAsync(id, ct));

    [HttpPost("{id:guid}/cancel")]
    [RequirePermission("hms.clinical")]
    public async Task<ActionResult<OrderDto>> Cancel(Guid id, CancellationToken ct) => Respond(await care.CancelOrderAsync(id, ct));
}

[Route("hms/claims")]
public sealed class ClaimsController(HospitalBillingService billing) : HmsControllerBase
{
    [HttpGet]
    [RequirePermission("hms.claims")]
    public async Task<ActionResult<IReadOnlyList<ClaimDto>>> List([FromQuery] string? payer, [FromQuery] DateOnly from, [FromQuery] DateOnly to, [FromQuery] ClaimStatus? status,
        CancellationToken ct) => Ok(await billing.ClaimsAsync(payer, from, to, status, ct));

    [HttpPost("submit")]
    [RequirePermission("hms.claims")]
    public async Task<ActionResult<ClaimSubmissionDto>> Submit(SubmitClaimsRequest request, CancellationToken ct) => Respond(await billing.SubmitClaimsAsync(request, ct));
}
