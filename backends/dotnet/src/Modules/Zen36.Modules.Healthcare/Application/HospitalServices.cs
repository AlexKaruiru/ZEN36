using Microsoft.Extensions.Options;
using Zen36.Modules.Healthcare.Domain;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Healthcare.Application;

/// <summary>Shared lookups for the hospital services.</summary>
public abstract class HospitalServiceBase(IHospitalRepository store, ICurrentUser currentUser)
{
    protected IHospitalRepository Store => store;

    protected ICurrentUser User => currentUser;

    protected string Me => currentUser.UserName ?? string.Empty;

    internal static string Norm(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    protected async Task<T?> One<T>(System.Linq.Expressions.Expression<Func<T, bool>> where, CancellationToken ct)
        where T : Entity => (await store.ListAsync(where, ct)).FirstOrDefault();

    protected Task<Payer?> PayerAsync(string? code, CancellationToken ct) => One<Payer>(p => p.Code == Norm(code), ct);

    protected Task<MedicalService?> ServiceAsync(string? code, CancellationToken ct) => One<MedicalService>(s => s.Code == Norm(code), ct);

    protected Task<Patient?> PatientAsync(string? no, CancellationToken ct) => One<Patient>(p => p.PatientNo == Norm(no), ct);

    /// <summary>The visit if it exists and its branch is in the user's scope.</summary>
    protected async Task<Visit?> VisitAsync(string? no, CancellationToken ct) =>
        await One<Visit>(v => v.VisitNo == Norm(no), ct) is { } v && currentUser.CanSeeOrgUnit(v.Branch) ? v : null;

    protected async Task<Result<(Visit Visit, ClinicalOrder Order)>> OrderAsync(Guid orderId, CancellationToken ct)
    {
        if (await One<ClinicalOrder>(o => o.Id == orderId, ct) is not { } order
            || await One<Visit>(v => v.Id == order.VisitId, ct) is not { } visit || !currentUser.CanSeeOrgUnit(visit.Branch))
        {
            return HmsErrors.NotFound("Order", orderId.ToString());
        }

        return visit.IsOpen ? (visit, order) : HmsErrors.VisitClosed(visit.VisitNo);
    }
}

public sealed class HospitalSetupService(IHospitalRepository store, IHospitalUnitOfWork unitOfWork, ICurrentUser currentUser, IOptions<HealthcareOptions> options)
    : HospitalServiceBase(store, currentUser)
{
    public async Task<Result<PayerDto>> CreatePayerAsync(CreatePayerRequest request, CancellationToken cancellationToken)
    {
        var created = Payer.Create(request.Code, request.Name, request.Kind, request.CoPayPercent, request.RequiresPreAuth);
        if (created.IsFailure)
        {
            return created.Error;
        }

        Store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? Dto(created.Value) : HmsErrors.Exists("Payer", created.Value.Code);
    }

    public async Task<Result<PayerDto>> UpdatePayerAsync(string code, UpdatePayerRequest r, CancellationToken cancellationToken)
    {
        if (await PayerAsync(code, cancellationToken) is not { } payer)
        {
            return HmsErrors.NotFound("Payer", code);
        }

        var updated = payer.Update(r.Name, r.CoPayPercent, r.RequiresPreAuth, r.IsActive);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(payer);
    }

    public async Task<IReadOnlyList<PayerDto>> ListPayersAsync(CancellationToken cancellationToken) =>
        [.. (await Store.ListAsync<Payer>(null, cancellationToken)).OrderBy(p => p.Code).Select(Dto)];

    public async Task<Result<ServiceDto>> CreateServiceAsync(CreateServiceRequest request, CancellationToken cancellationToken)
    {
        var created = MedicalService.Create(request.Code, request.Name, request.Department, request.IncomeAccountCode, request.Price, request.ItemCode);
        if (created.IsFailure)
        {
            return created.Error;
        }

        Store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? Dto(created.Value) : HmsErrors.Exists("Service", created.Value.Code);
    }

    public async Task<Result<ServiceDto>> UpdateServiceAsync(string code, UpdateServiceRequest request, CancellationToken cancellationToken)
    {
        if (await ServiceAsync(code, cancellationToken) is not { } service)
        {
            return HmsErrors.NotFound("Service", code);
        }

        var updated = service.Update(request.Name, request.Price, request.IsActive, request.IncomeAccountCode);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(service);
    }

    /// <summary>A payer's own rate, or that it does not cover the service; a null price and not excluded removes the payer's rate.</summary>
    public async Task<Result<ServiceDto>> SetPayerPriceAsync(string code, SetPayerPriceRequest request, CancellationToken cancellationToken)
    {
        if (await ServiceAsync(code, cancellationToken) is not { } service)
        {
            return HmsErrors.NotFound("Service", code);
        }

        if (await PayerAsync(request.PayerCode, cancellationToken) is not { Kind: not PayerKind.Cash } payer)
        {
            return HmsErrors.NotFound("Payer (insurer, scheme or corporate)", request.PayerCode);
        }

        if (request.Price is null && !request.Excluded)
        {
            service.RemovePayerPrice(payer.Code);
        }
        else if (service.SetPayerPrice(payer.Code, request.Price, request.Excluded) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(service);
    }

    public async Task<IReadOnlyList<ServiceDto>> ListServicesAsync(Department? department, CancellationToken cancellationToken) =>
        [.. (await Store.ListAsync<MedicalService>(s => department == null || s.Department == department, cancellationToken)).OrderBy(s => s.Code).Select(Dto)];

    public async Task<Result<WardDto>> CreateWardAsync(CreateWardRequest request, CancellationToken cancellationToken)
    {
        if (await ServiceAsync(request.BedServiceCode, cancellationToken) is not { Department: Department.Ward } bed)
        {
            return HmsErrors.NotFound("Ward (bed charge) service", request.BedServiceCode);
        }

        var created = Ward.Create(request.Code, request.Name, request.Gender, request.BedCount, bed.Code, request.Branch);
        if (created.IsFailure)
        {
            return created.Error;
        }

        Store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? new WardDto(created.Value.Code, created.Value.Name, created.Value.Gender, created.Value.BedCount, 0,
            created.Value.BedCount, bed.Code, created.Value.Branch) : HmsErrors.Exists("Ward", created.Value.Code);
    }

    public async Task<Result<WardDto>> UpdateWardAsync(string code, UpdateWardRequest r, CancellationToken cancellationToken)
    {
        if (await One<Ward>(w => w.Code == Norm(code), cancellationToken) is not { } ward || !User.CanSeeOrgUnit(ward.Branch))
        {
            return HmsErrors.NotFound("Ward", code);
        }

        if (await ServiceAsync(r.BedServiceCode, cancellationToken) is not { Department: Department.Ward } bed)
        {
            return HmsErrors.NotFound("Ward (bed charge) service", r.BedServiceCode);
        }

        var taken = (await Store.ListAsync<Visit>(v => v.WardId == ward.Id && v.AdmittedAt != null && v.DischargedAt == null, cancellationToken)).Select(v => v.BedNo).ToList();
        var updated = ward.Update(r.Name, r.BedCount, bed.Code, taken.Select(b => int.TryParse(b, out var n) ? n : 0).DefaultIfEmpty().Max());
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new WardDto(ward.Code, ward.Name, ward.Gender, ward.BedCount, taken.Count, ward.BedCount - taken.Count, ward.BedServiceCode, ward.Branch);
    }

    public async Task<IReadOnlyList<WardDto>> ListWardsAsync(CancellationToken cancellationToken)
    {
        var occupied = (await Store.ListAsync<Visit>(v => v.AdmittedAt != null && v.DischargedAt == null, cancellationToken)).GroupBy(v => v.WardId).ToDictionary(g => g.Key!.Value, g => g.Count());
        return [.. (await Store.ListAsync<Ward>(null, cancellationToken)).Where(w => User.CanSeeOrgUnit(w.Branch)).OrderBy(w => w.Code)
            .Select(w => new WardDto(w.Code, w.Name, w.Gender, w.BedCount, occupied.GetValueOrDefault(w.Id), w.BedCount - occupied.GetValueOrDefault(w.Id), w.BedServiceCode, w.Branch))];
    }

    private PayerDto Dto(Payer p) => new(p.Code, p.Name, p.Kind, p.CoPayPercent, p.RequiresPreAuth, p.IsActive, p.Kind == PayerKind.Cash ? null : options.Value.PayerPrefix + p.Code);

    internal static ServiceDto Dto(MedicalService s) => new(s.Code, s.Name, s.Department, s.IncomeAccountCode, s.Price, s.ItemCode, s.IsActive,
        [.. s.Prices.OrderBy(p => p.PayerCode).Select(p => new PayerPriceDto(p.PayerCode, p.Price, p.Excluded))]);
}

public sealed class CareService(IHospitalRepository store, IHospitalUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock, IStockIssuing stock, IOptions<HealthcareOptions> options)
    : HospitalServiceBase(store, currentUser)
{
    public async Task<Result<PatientDto>> RegisterPatientAsync(RegisterPatientRequest request, CancellationToken cancellationToken)
    {
        if (request.DateOfBirth > clock.Today)
        {
            return HmsErrors.Invalid("Date of birth cannot be in the future.");
        }

        if (await SameIdAsync(null, request.NationalId, cancellationToken) is { } same)
        {
            return HmsErrors.Exists("A patient with this ID", $"{request.NationalId!.Trim()} ({same.PatientNo})");
        }

        var number = HmsErrors.Opt(request.PatientNo) ?? await NextPatientNoAsync(cancellationToken);
        var created = Patient.Register(number, request.FirstName, request.LastName, request.Gender, request.DateOfBirth, request.NationalId, request.Phone,
            request.NextOfKinName, request.NextOfKinPhone, options.Value.PatientPrefix);
        if (created.IsFailure)
        {
            return created.Error;
        }

        Store.Add(created.Value);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? await DtoAsync(created.Value, cancellationToken) : HmsErrors.Exists("Patient", created.Value.PatientNo);
    }

    public async Task<Result<PatientDto>> GetPatientAsync(string patientNo, CancellationToken cancellationToken) =>
        await PatientAsync(patientNo, cancellationToken) is { } p ? await DtoAsync(p, cancellationToken) : HmsErrors.NotFound("Patient", patientNo);

    public async Task<Result<PatientDto>> UpdatePatientAsync(string patientNo, UpdatePatientRequest r, CancellationToken cancellationToken)
    {
        if (await PatientAsync(patientNo, cancellationToken) is not { } patient)
        {
            return HmsErrors.NotFound("Patient", patientNo);
        }

        if (r.DateOfBirth > clock.Today)
        {
            return HmsErrors.Invalid("Date of birth cannot be in the future.");
        }

        if (await SameIdAsync(patient.PatientNo, r.NationalId, cancellationToken) is { } same)
        {
            return HmsErrors.Exists("A patient with this ID", $"{r.NationalId!.Trim()} ({same.PatientNo})");
        }

        var updated = patient.Update(r.FirstName, r.LastName, r.Gender, r.DateOfBirth, r.NationalId, r.Phone, r.NextOfKinName, r.NextOfKinPhone);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(patient, cancellationToken);
    }

    private async Task<Patient?> SameIdAsync(string? exceptPatientNo, string? nationalId, CancellationToken ct) =>
        HmsErrors.Opt(nationalId)?.ToUpperInvariant() is { } id ? await One<Patient>(p => p.NationalId != null && p.NationalId.ToUpper() == id && p.PatientNo != exceptPatientNo, ct) : null;

    /// <summary>P0001, P0002, ... after the latest number of that kind.</summary>
    private async Task<string> NextPatientNoAsync(CancellationToken ct)
    {
        var last = (await Store.ListAsync<Patient>(p => p.PatientNo.StartsWith("P"), ct))
            .Select(p => int.TryParse(p.PatientNo.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty().Max();
        return $"P{last + 1:0000}";
    }

    /// <summary>By patient number, name, phone or national ID; nothing typed: the latest registered (up to 50).</summary>
    public async Task<IReadOnlyList<PatientDto>> SearchPatientsAsync(string text, CancellationToken cancellationToken)
    {
        var t = (text ?? string.Empty).Trim().ToUpperInvariant();
        var found = t.Length == 0
            ? await Store.NewestAsync<Patient>(null, 50, cancellationToken)
            : [.. (await Store.NewestAsync<Patient>(p => p.PatientNo.Contains(t) || (p.FirstName + " " + p.LastName).ToUpper().Contains(t)
                || (p.Phone != null && p.Phone.Contains(t)) || (p.NationalId != null && p.NationalId.ToUpper() == t), 50, cancellationToken)).OrderBy(p => p.PatientNo)];
        var ids = found.Select(p => p.Id).ToList();
        var open = (await Store.ListAsync<Visit>(v => ids.Contains(v.PatientId) && v.ClosedAt == null, cancellationToken)).ToDictionary(v => v.PatientId, v => v.VisitNo);
        return [.. found.Select(p => Dto(p, open.GetValueOrDefault(p.Id)))];
    }

    public async Task<Result<PatientDto>> SetCoverAsync(string patientNo, SetCoverRequest request, CancellationToken cancellationToken)
    {
        if (await PatientAsync(patientNo, cancellationToken) is not { } patient)
        {
            return HmsErrors.NotFound("Patient", patientNo);
        }

        if (await PayerAsync(request.PayerCode, cancellationToken) is not { Kind: not PayerKind.Cash, IsActive: true } payer)
        {
            return HmsErrors.NotFound("Active payer (insurer, scheme or corporate)", request.PayerCode);
        }

        if (patient.SetCover(payer.Code, request.MemberNo, request.ValidTo) is { IsFailure: true } failed)
        {
            return failed.Error;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(patient, cancellationToken);
    }

    public async Task<Result<AppointmentDto>> BookAsync(BookAppointmentRequest request, CancellationToken cancellationToken)
    {
        if (await PatientAsync(request.PatientNo, cancellationToken) is not { Status: PatientStatus.Active } patient)
        {
            return HmsErrors.NotFound("Patient", request.PatientNo);
        }

        if (!HmsErrors.Text(request.Clinician, 100) || request.Minutes is < 5 or > 480 || request.Reason?.Trim().Length > 500 || request.StartsAt < clock.UtcNow)
        {
            return HmsErrors.Invalid("Appointment: a clinician, 5-480 minutes, a reason up to 500 characters, not in the past.");
        }

        var clinician = request.Clinician.Trim();
        var ends = request.StartsAt.AddMinutes(request.Minutes);
        var clash = (await Store.ListAsync<Appointment>(a => a.Status == AppointmentStatus.Booked && a.Clinician == clinician, cancellationToken))
            .FirstOrDefault(a => a.StartsAt < ends && request.StartsAt < a.EndsAt);
        if (clash is not null)
        {
            return HmsErrors.Rule("slot_taken", $"{clinician} is booked from {BusinessTime.Local(clash.StartsAt):HH:mm} to {BusinessTime.Local(clash.EndsAt):HH:mm} that day.");
        }

        var appointment = new Appointment(patient.Id, clinician, request.StartsAt, request.Minutes, HmsErrors.Opt(request.Reason), HmsErrors.Opt(request.Branch));
        Store.Add(appointment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(appointment, patient);
    }

    /// <summary>One day, or every day up to and with <paramref name="until"/>: a month as a calendar shows it, with the weeks around it.</summary>
    public async Task<Result<List<AppointmentDto>>> AppointmentsAsync(DateOnly date, DateOnly? until, string? clinician, CancellationToken cancellationToken)
    {
        var last = until ?? date;
        if (last < date || last.DayNumber - date.DayNumber >= 62)
        {
            return HmsErrors.Invalid("Appointments: the last day is not before the first, and at most 62 days at once.");
        }

        var from = BusinessTime.StartOf(date);
        var to = BusinessTime.StartOf(last.AddDays(1));
        var list = (await Store.ListAsync<Appointment>(a => a.StartsAt >= from && a.StartsAt < to, cancellationToken))
            .Where(a => (string.IsNullOrWhiteSpace(clinician) || a.Clinician.Equals(clinician.Trim(), StringComparison.OrdinalIgnoreCase)) && User.CanSeeOrgUnit(a.Branch)).ToList();
        var ids = list.Select(a => a.PatientId).ToList();
        var patients = (await Store.ListAsync<Patient>(p => ids.Contains(p.Id), cancellationToken)).ToDictionary(p => p.Id);
        return list.OrderBy(a => a.StartsAt).Select(a => Dto(a, patients[a.PatientId])).ToList();
    }

    /// <summary>The patient arrived: opens their visit (or uses the one already open), paid by the payer given or cash.</summary>
    public async Task<Result<AppointmentDto>> ArriveAsync(Guid id, string? payerCode, CancellationToken cancellationToken)
    {
        if (await One<Appointment>(a => a.Id == id, cancellationToken) is not { Status: AppointmentStatus.Booked } appointment)
        {
            return HmsErrors.NotFound("Booked appointment", id.ToString());
        }

        var patient = (await One<Patient>(p => p.Id == appointment.PatientId, cancellationToken))!;
        var visitNo = (await One<Visit>(v => v.PatientId == patient.Id && v.ClosedAt == null, cancellationToken))?.VisitNo;
        if (visitNo is null)
        {
            var opened = await OpenVisitAsync(new(patient.PatientNo, payerCode, appointment.Branch), cancellationToken);
            if (opened.IsFailure)
            {
                return opened.Error;
            }

            visitNo = opened.Value.VisitNo;
        }

        appointment.Arrived(visitNo);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(appointment, patient);
    }

    public async Task<Result<AppointmentDto>> CloseAppointmentAsync(Guid id, bool noShow, CancellationToken cancellationToken)
    {
        if (await One<Appointment>(a => a.Id == id, cancellationToken) is not { Status: AppointmentStatus.Booked } appointment)
        {
            return HmsErrors.NotFound("Booked appointment", id.ToString());
        }

        appointment.Close(noShow ? AppointmentStatus.NoShow : AppointmentStatus.Cancelled);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(appointment, (await One<Patient>(p => p.Id == appointment.PatientId, cancellationToken))!);
    }

    /// <summary>Opens a visit (one open at a time). A non-cash payer needs the patient's cover, valid today.</summary>
    public async Task<Result<VisitDto>> OpenVisitAsync(OpenVisitRequest request, CancellationToken cancellationToken)
    {
        if (await PatientAsync(request.PatientNo, cancellationToken) is not { } patient)
        {
            return HmsErrors.NotFound("Patient", request.PatientNo);
        }

        if (patient.Status != PatientStatus.Active)
        {
            return HmsErrors.Rule("patient_deceased", $"Patient {patient.PatientNo} is recorded as deceased.");
        }

        if (await One<Visit>(v => v.PatientId == patient.Id && v.ClosedAt == null, cancellationToken) is { } open)
        {
            return HmsErrors.Rule("visit_open", $"Patient {patient.PatientNo} already has visit {open.VisitNo} open.");
        }

        var payerCode = string.IsNullOrWhiteSpace(request.PayerCode) ? options.Value.CashPayerCode : Norm(request.PayerCode);
        var payer = await PayerAsync(payerCode, cancellationToken);
        if (payer is null && payerCode == Norm(options.Value.CashPayerCode))
        {
            Store.Add(payer = Payer.Create(payerCode, "Cash", PayerKind.Cash, 0, false).Value); // the cash payer exists from the first cash visit
        }

        if (payer is not { IsActive: true })
        {
            return HmsErrors.NotFound("Active payer", payerCode);
        }

        string? memberNo = null;
        if (payer.Kind != PayerKind.Cash)
        {
            if (patient.Covers.FirstOrDefault(c => c.PayerCode == payer.Code) is not { } cover || cover.ValidTo < clock.Today)
            {
                return HmsErrors.Rule("no_cover", $"Patient {patient.PatientNo} has no valid {payer.Code} cover today.");
            }

            memberNo = cover.MemberNo;
        }

        var prefix = $"V{clock.Today:yyMMdd}-";
        var today = (await Store.ListAsync<Visit>(v => v.VisitNo.StartsWith(prefix), cancellationToken)).Count;
        var visit = new Visit($"{prefix}{today + 1:0000}", patient.Id, payer.Code, memberNo, HmsErrors.Opt(request.Branch), clock.UtcNow);
        visit.SetPreAuth(request.PreAuthNo);
        Store.Add(visit);
        return await unitOfWork.TrySaveChangesAsync(cancellationToken) ? await VisitDtoAsync(visit, cancellationToken) : HmsErrors.Exists("Visit", visit.VisitNo);
    }

    public async Task<Result<VisitDto>> GetVisitAsync(string visitNo, CancellationToken cancellationToken) =>
        await VisitAsync(visitNo, cancellationToken) is { } v ? await VisitDtoAsync(v, cancellationToken) : HmsErrors.NotFound("Visit", visitNo);

    /// <summary>Open visits waiting at a stage (all stages when null), oldest first, within the user's branches.</summary>
    public async Task<IReadOnlyList<QueueEntryDto>> QueueAsync(VisitStage? stage, CancellationToken cancellationToken)
    {
        var visits = (await Store.ListAsync<Visit>(v => v.ClosedAt == null && (stage == null || v.Stage == stage), cancellationToken)).Where(v => User.CanSeeOrgUnit(v.Branch)).ToList();
        var ids = visits.Select(v => v.PatientId).ToList();
        var visitIds = visits.Select(v => v.Id).ToList();
        var patients = (await Store.ListAsync<Patient>(p => ids.Contains(p.Id), cancellationToken)).ToDictionary(p => p.Id);
        var pending = (await Store.ListAsync<ClinicalOrder>(o => visitIds.Contains(o.VisitId) && (o.Status == OrderStatus.Ordered || o.Status == OrderStatus.Resulted), cancellationToken))
            .GroupBy(o => o.VisitId).ToDictionary(g => g.Key, g => g.Count());
        return [.. visits.OrderBy(v => v.StartedAt)
            .Select(v => new QueueEntryDto(v.VisitNo, patients[v.PatientId].PatientNo, patients[v.PatientId].FullName,
                patients[v.PatientId].Gender, v.Stage, v.PayerCode, v.StartedAt, pending.GetValueOrDefault(v.Id), v.InBed))];
    }

    public Task<Result<VisitDto>> MoveAsync(string visitNo, VisitStage stage, CancellationToken cancellationToken) =>
        OnOpenVisit(visitNo, v =>
        {
            if (!Enum.IsDefined(stage) || v.InBed && stage != VisitStage.Ward || !v.InBed && stage == VisitStage.Ward)
            {
                return HmsErrors.Invalid("Stage: Ward only (and always) while the patient is in a bed.");
            }

            v.MoveTo(stage);
            return Result.Success();
        }, cancellationToken);

    public Task<Result<VisitDto>> SetPreAuthAsync(string visitNo, string? preAuthNo, CancellationToken cancellationToken) =>
        OnOpenVisit(visitNo, v =>
        {
            if (preAuthNo?.Trim().Length > 50)
            {
                return HmsErrors.Invalid("Pre-authorisation number: up to 50 characters.");
            }

            v.SetPreAuth(preAuthNo);
            return Result.Success();
        }, cancellationToken);

    public Task<Result<VisitDto>> TakeVitalsAsync(string visitNo, VitalsRequest r, CancellationToken cancellationToken) =>
        OnOpenVisit(visitNo, v =>
        {
            var taken = Vitals.Take(v.Id, clock.UtcNow, Me, r.TemperatureC, r.Pulse, r.Systolic, r.Diastolic, r.RespiratoryRate, r.SpO2, r.WeightKg, r.HeightCm);
            if (taken.IsFailure)
            {
                return taken.Error;
            }

            Store.Add(taken.Value);
            if (v.Stage == VisitStage.Triage)
            {
                v.MoveTo(VisitStage.Consultation);
            }

            return Result.Success();
        }, cancellationToken);

    public Task<Result<VisitDto>> AddNoteAsync(string visitNo, NoteRequest request, CancellationToken cancellationToken) =>
        OnOpenVisit(visitNo, v =>
        {
            if (!Enum.IsDefined(request.Kind) || !HmsErrors.Text(request.Text, 8000))
            {
                return HmsErrors.Invalid("Note: a kind and 1 to 8000 characters.");
            }

            Store.Add(new ClinicalNote(v.Id, request.Kind, request.Text.Trim(), Me, clock.UtcNow));
            return Result.Success();
        }, cancellationToken);

    public async Task<Result<VisitDto>> AddDiagnosisAsync(string visitNo, DiagnosisRequest request, CancellationToken cancellationToken)
    {
        var code = Norm(request.Icd10Code);
        if (!Diagnosis.ValidIcd10(code) || !HmsErrors.Text(request.Description, 300))
        {
            return HmsErrors.Invalid("Diagnosis: an ICD-10 code (letter, digit, then up to 6 more, e.g. B54 or J45.9) and a description up to 300 characters.");
        }

        if (await VisitAsync(visitNo, cancellationToken) is not { } visit)
        {
            return HmsErrors.NotFound("Visit", visitNo);
        }

        var existing = await Store.ListAsync<Diagnosis>(d => d.VisitId == visit.Id, cancellationToken);
        if (existing.Any(d => d.Icd10Code == code))
        {
            return HmsErrors.Exists("Diagnosis", code);
        }

        var primary = request.Primary || existing.Count == 0;
        if (primary)
        {
            existing.ForEach(d => d.NotPrimary());
        }

        Store.Add(new Diagnosis(visit.Id, code, request.Description.Trim(), primary, Me));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await VisitDtoAsync(visit, cancellationToken);
    }

    /// <summary>Orders a service; charged at once at the payer's terms (pharmacy when dispensed). The visit moves to lab/imaging/pharmacy for those orders.</summary>
    public async Task<Result<OrderDto>> OrderAsync(string visitNo, OrderRequest request, CancellationToken cancellationToken)
    {
        if (await VisitAsync(visitNo, cancellationToken) is not { } visit)
        {
            return HmsErrors.NotFound("Visit", visitNo);
        }

        if (!visit.IsOpen)
        {
            return HmsErrors.VisitClosed(visit.VisitNo);
        }

        if (await ServiceAsync(request.ServiceCode, cancellationToken) is not { IsActive: true } service)
        {
            return HmsErrors.NotFound("Active service", request.ServiceCode);
        }

        if (request.Quantity <= 0 || request.Quantity > 10_000 || decimal.Round(request.Quantity, 3) != request.Quantity || request.Instructions?.Trim().Length > 1000
            || service.Department == Department.Ward)
        {
            return HmsErrors.Invalid("Order: quantity above 0 (3 decimals), instructions up to 1000 characters; bed days are charged on discharge.");
        }

        var order = new ClinicalOrder(visit.Id, service.Id, service.Department, request.Quantity, request.Instructions, Me, clock.UtcNow);
        Store.Add(order);
        if (service.Department != Department.Pharmacy)
        {
            await ChargeAsync(visit, service, order.Id, request.Quantity, cancellationToken);
        }

        if (!visit.InBed && service.Department is Department.Laboratory or Department.Imaging or Department.Pharmacy)
        {
            visit.MoveTo(service.Department switch { Department.Laboratory => VisitStage.Laboratory, Department.Imaging => VisitStage.Imaging, _ => VisitStage.Pharmacy });
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Dto(order, service);
    }

    /// <summary>Open orders of a department (lab, imaging, pharmacy...) waiting to be worked on, oldest first.</summary>
    public async Task<IReadOnlyList<WorklistEntryDto>> WorklistAsync(Department department, CancellationToken cancellationToken)
    {
        var orders = await Store.ListAsync<ClinicalOrder>(o => o.Department == department && (o.Status == OrderStatus.Ordered || o.Status == OrderStatus.Resulted), cancellationToken);
        var visitIds = orders.Select(o => o.VisitId).ToList();
        var visits = (await Store.ListAsync<Visit>(v => visitIds.Contains(v.Id) && v.ClosedAt == null, cancellationToken)).Where(v => User.CanSeeOrgUnit(v.Branch)).ToDictionary(v => v.Id);
        var patientIds = visits.Values.Select(v => v.PatientId).ToList();
        var patients = (await Store.ListAsync<Patient>(p => patientIds.Contains(p.Id), cancellationToken)).ToDictionary(p => p.Id);
        var services = (await Store.ListAsync<MedicalService>(s => s.Department == department, cancellationToken)).ToDictionary(s => s.Id);
        return [.. orders.Where(o => visits.ContainsKey(o.VisitId)).OrderBy(o => o.OrderedAt).Select(o =>
        {
            var v = visits[o.VisitId];
            return new WorklistEntryDto(o.Id, v.VisitNo, patients[v.PatientId].PatientNo, patients[v.PatientId].FullName, services[o.ServiceId].Code, services[o.ServiceId].Name,
                o.Quantity, o.Instructions, o.Status, o.OrderedAt, o.Result, o.Abnormal, o.ResultBy);
        })];
    }

    public Task<Result<OrderDto>> RecordResultAsync(Guid orderId, ResultRequest request, CancellationToken cancellationToken) =>
        OnOrder(orderId, (_, o) => Task.FromResult(o.Record(request.Result, request.Abnormal, Me, clock.UtcNow)), cancellationToken);

    public Task<Result<OrderDto>> VerifyAsync(Guid orderId, CancellationToken cancellationToken) =>
        OnOrder(orderId, (_, o) => Task.FromResult(o.Verify(Me, clock.UtcNow)), cancellationToken);

    public Task<Result<OrderDto>> DoneAsync(Guid orderId, CancellationToken cancellationToken) =>
        OnOrder(orderId, (_, o) => Task.FromResult(o.Done(Me, clock.UtcNow)), cancellationToken);

    /// <summary>Cancels an order not yet worked on and removes its charge.</summary>
    public Task<Result<OrderDto>> CancelOrderAsync(Guid orderId, CancellationToken cancellationToken) =>
        OnOrder(orderId, async (_, o) =>
        {
            var cancelled = o.Cancel();
            if (cancelled.IsSuccess)
            {
                foreach (var c in await Store.ListAsync<Charge>(c => c.OrderId == o.Id, cancellationToken))
                {
                    Store.Remove(c);
                }
            }

            return cancelled;
        }, cancellationToken);

    /// <summary>Issues the drug from the pharmacy store (inventory, at cost) and charges it. Not enough stock: refused, nothing changes.</summary>
    public Task<Result<OrderDto>> DispenseAsync(Guid orderId, CancellationToken cancellationToken) =>
        OnOrder(orderId, async (visit, o) =>
        {
            var o2 = options.Value;
            if (string.IsNullOrWhiteSpace(o2.PharmacyWarehouseCode) || string.IsNullOrWhiteSpace(o2.DrugCostAccountCode))
            {
                return HmsErrors.Rule("pharmacy_not_configured", "Set Healthcare:PharmacyWarehouseCode and Healthcare:DrugCostAccountCode before dispensing.");
            }

            if (o.Status != OrderStatus.Ordered || o.Department != Department.Pharmacy)
            {
                return HmsErrors.Rule("order_state", "Only an open pharmacy order can be dispensed.");
            }

            var service = (await One<MedicalService>(s => s.Id == o.ServiceId, cancellationToken))!;
            var issued = await stock.IssueAsync(new($"hms:disp:{o.Id}", "hms", Me, clock.Today, o2.PharmacyWarehouseCode, o2.DrugCostAccountCode, visit.VisitNo,
                [new(service.ItemCode!, o.Quantity)]), cancellationToken);
            if (issued.IsFailure)
            {
                return issued.Error;
            }

            if (!issued.Value.Posted)
            {
                return HmsErrors.Rule("not_dispensed", $"Stock did not move: {issued.Value.PostingError}");
            }

            await ChargeAsync(visit, service, o.Id, o.Quantity, cancellationToken);
            return o.Dispensed(issued.Value.Number, Me, clock.UtcNow);
        }, cancellationToken);

    /// <summary>Admits the patient to a ward bed (a free one when none is given); the ward's gender must match.</summary>
    public async Task<Result<VisitDto>> AdmitAsync(string visitNo, AdmitRequest request, CancellationToken cancellationToken)
    {
        if (await VisitAsync(visitNo, cancellationToken) is not { IsOpen: true } visit)
        {
            return HmsErrors.NotFound("Open visit", visitNo);
        }

        var bed = await BedAsync(visit, request, cancellationToken);
        if (bed.IsFailure)
        {
            return bed.Error;
        }

        if (visit.InBed)
        {
            visit.Transfer(bed.Value.Ward.Id, bed.Value.BedNo);
        }
        else
        {
            visit.Admit(bed.Value.Ward.Id, bed.Value.BedNo, clock.UtcNow);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await VisitDtoAsync(visit, cancellationToken);
    }

    /// <summary>Discharges an inpatient and charges the bed days (nights, at least one) at the current ward's rate.</summary>
    public async Task<Result<VisitDto>> DischargeAsync(string visitNo, CancellationToken cancellationToken)
    {
        if (await VisitAsync(visitNo, cancellationToken) is not { InBed: true, IsOpen: true } visit)
        {
            return HmsErrors.NotFound("Visit with a patient in a bed", visitNo);
        }

        var ward = (await One<Ward>(w => w.Id == visit.WardId, cancellationToken))!;
        var service = (await ServiceAsync(ward.BedServiceCode, cancellationToken))!;
        await ChargeAsync(visit, service, null, visit.BedDays(clock.Today), cancellationToken);
        visit.Discharge(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await VisitDtoAsync(visit, cancellationToken);
    }

    public async Task<Result<PatientDto>> RecordDeathAsync(string patientNo, DateOnly on, CancellationToken cancellationToken)
    {
        if (await PatientAsync(patientNo, cancellationToken) is not { Status: PatientStatus.Active } patient || on > clock.Today)
        {
            return HmsErrors.NotFound("Living patient (date not in the future)", patientNo);
        }

        patient.Died(on);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await DtoAsync(patient, cancellationToken);
    }

    /// <summary>
    /// The visit as far as the user may see it: notes, diagnoses and orders are for clinicians, vitals for triage too, charges for
    /// clinicians and billing. For everybody else those parts are empty, whichever call returned the visit.
    /// </summary>
    internal async Task<VisitDto> VisitDtoAsync(Visit v, CancellationToken ct)
    {
        var clinical = User.HasPermission("hms.clinical");
        var triage = clinical || User.HasPermission("hms.triage");
        var money = clinical || User.HasPermission("hms.billing");
        var patient = (await One<Patient>(p => p.Id == v.PatientId, ct))!;
        var ward = v.WardId is { } wid ? await One<Ward>(w => w.Id == wid, ct) : null;
        var orders = await Store.ListAsync<ClinicalOrder>(o => o.VisitId == v.Id, ct);
        var serviceIds = orders.Select(o => o.ServiceId).Distinct().ToList();
        var services = (await Store.ListAsync<MedicalService>(s => serviceIds.Contains(s.Id), ct)).ToDictionary(s => s.Id);
        var pending = orders.Count(o => o.Status is OrderStatus.Ordered or OrderStatus.Resulted);
        var charges = !money ? [] : (await Store.ListAsync<Charge>(c => c.VisitId == v.Id, ct)).OrderBy(c => c.ChargedOn).ThenBy(c => c.CreatedAt).ToList();
        return new VisitDto(v.VisitNo, patient.PatientNo, patient.FullName, v.Type, v.Stage, v.PayerCode, v.MemberNo, v.PreAuthNo, v.Branch, v.StartedAt, ward?.Code, v.BedNo,
            v.AdmittedAt, v.DischargedAt, v.ClosedAt,
            [.. (triage ? await Store.ListAsync<Vitals>(x => x.VisitId == v.Id, ct) : []).OrderBy(x => x.TakenAt).Select(x => new VitalsDto(x.TakenAt, x.TakenBy, x.TemperatureC, x.Pulse, x.Systolic,
                x.Diastolic, x.RespiratoryRate, x.SpO2, x.WeightKg, x.HeightCm,
                x is { WeightKg: { } w, HeightCm: { } h } ? decimal.Round(w / (h / 100 * (h / 100)), 1, MidpointRounding.AwayFromZero) : null))],
            [.. (clinical ? await Store.ListAsync<ClinicalNote>(n => n.VisitId == v.Id, ct) : []).OrderBy(n => n.WrittenAt).Select(n => new NoteDto(n.Kind, n.Text, n.WrittenBy, n.WrittenAt))],
            [.. (clinical ? await Store.ListAsync<Diagnosis>(d => d.VisitId == v.Id, ct) : []).OrderByDescending(d => d.IsPrimary).ThenBy(d => d.Icd10Code)
                .Select(d => new DiagnosisDto(d.Icd10Code, d.Description, d.IsPrimary, d.DiagnosedBy))],
            [.. orders.Where(_ => clinical).OrderBy(o => o.OrderedAt).Select(o => Dto(o, services[o.ServiceId]))],
            [.. charges.Select(c => new ChargeDto(c.Description, c.Department, c.Quantity, c.UnitPrice, c.Amount, c.PayerShare, c.PatientShare, c.ChargedOn))],
            charges.Sum(c => c.Amount), charges.Sum(c => c.PayerShare), charges.Sum(c => c.PatientShare), pending);
    }

    private async Task ChargeAsync(Visit visit, MedicalService service, Guid? orderId, decimal quantity, CancellationToken ct)
    {
        var payer = (await PayerAsync(visit.PayerCode, ct))!;
        var (unit, payerShare) = Pricing.Price(service, payer, quantity);
        Store.Add(new Charge(visit.Id, service.Id, orderId, service.Name, service.IncomeAccountCode, service.Department, quantity, unit, payerShare, clock.Today));
    }

    private async Task<Result<(Ward Ward, string BedNo)>> BedAsync(Visit visit, AdmitRequest request, CancellationToken ct)
    {
        if (await One<Ward>(w => w.Code == Norm(request.WardCode), ct) is not { } ward || !User.CanSeeOrgUnit(ward.Branch))
        {
            return HmsErrors.NotFound("Ward", request.WardCode);
        }

        var patient = (await One<Patient>(p => p.Id == visit.PatientId, ct))!;
        if (ward.Gender is { } g && g != patient.Gender)
        {
            return HmsErrors.Invalid($"Ward {ward.Code} is for gender {g} only.");
        }

        var taken = (await Store.ListAsync<Visit>(v => v.WardId == ward.Id && v.AdmittedAt != null && v.DischargedAt == null && v.Id != visit.Id, ct)).Select(v => v.BedNo).ToHashSet();
        var bed = HmsErrors.Opt(request.BedNo) ?? Enumerable.Range(1, ward.BedCount).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault(b => !taken.Contains(b));
        if (bed is null)
        {
            return HmsErrors.Rule("ward_full", $"Ward {ward.Code} has no free bed.");
        }

        if (!int.TryParse(bed, out var n) || n < 1 || n > ward.BedCount || taken.Contains(bed))
        {
            return HmsErrors.Invalid($"Bed {bed} is not a free bed of ward {ward.Code} (1-{ward.BedCount}).");
        }

        return (ward, bed);
    }

    private async Task<Result<VisitDto>> OnOpenVisit(string visitNo, Func<Visit, Result> change, CancellationToken ct)
    {
        if (await VisitAsync(visitNo, ct) is not { } visit)
        {
            return HmsErrors.NotFound("Visit", visitNo);
        }

        if (!visit.IsOpen)
        {
            return HmsErrors.VisitClosed(visit.VisitNo);
        }

        var changed = change(visit);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return await VisitDtoAsync(visit, ct);
    }

    private async Task<Result<OrderDto>> OnOrder(Guid orderId, Func<Visit, ClinicalOrder, Task<Result>> change, CancellationToken ct)
    {
        var found = await OrderAsync(orderId, ct);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var (visit, order) = found.Value;
        var changed = await change(visit, order);
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        await unitOfWork.SaveChangesAsync(ct);
        return Dto(order, (await One<MedicalService>(s => s.Id == order.ServiceId, ct))!);
    }

    private async Task<PatientDto> DtoAsync(Patient p, CancellationToken ct) => Dto(p, (await One<Visit>(v => v.PatientId == p.Id && v.ClosedAt == null, ct))?.VisitNo);

    private static PatientDto Dto(Patient p, string? openVisitNo) =>
        new(p.PatientNo, p.FirstName, p.LastName, p.FullName, p.Gender, p.DateOfBirth, p.NationalId, p.Phone, p.NextOfKinName, p.NextOfKinPhone, p.CustomerCode, p.Status, p.DiedOn,
            [.. p.Covers.OrderBy(c => c.PayerCode).Select(c => new CoverDto(c.PayerCode, c.MemberNo, c.ValidTo))], openVisitNo);

    private static AppointmentDto Dto(Appointment a, Patient p) =>
        new(a.Id, p.PatientNo, p.FullName, a.Clinician, a.StartsAt, a.Minutes, a.Reason, a.Branch, a.Status, a.VisitNo);

    private static OrderDto Dto(ClinicalOrder o, MedicalService s) =>
        new(o.Id, s.Code, s.Name, o.Department, o.Quantity, o.Instructions, o.Status, o.OrderedBy, o.OrderedAt, o.Result, o.Abnormal, o.ResultBy, o.VerifiedBy);
}

public sealed class HospitalBillingService(IHospitalRepository store, IHospitalUnitOfWork unitOfWork, ICurrentUser currentUser, IClock clock, IReceivablesService receivables,
    ICustomerDirectory customers, IOptions<HealthcareOptions> options) : HospitalServiceBase(store, currentUser)
{
    /// <summary>
    /// Bills the visit and closes it: the patient's share to the patient's AR account ("HMS-visitno"), the payer's share to
    /// the payer's ("HMS-visitno-C", a pending claim). Inpatients must be discharged first; a payer requiring
    /// pre-authorisation needs the number on the visit. Safe to retry: invoices found by reference are not raised again.
    /// </summary>
    public async Task<Result<BillDto>> BillAsync(string visitNo, CancellationToken cancellationToken)
    {
        var o = options.Value;
        if (string.IsNullOrWhiteSpace(o.CurrencyCode) || string.IsNullOrWhiteSpace(o.ReceivableAccountCode))
        {
            return HmsErrors.BillingNotConfigured;
        }

        if (await VisitAsync(visitNo, cancellationToken) is not { } visit)
        {
            return HmsErrors.NotFound("Visit", visitNo);
        }

        if (!visit.IsOpen)
        {
            return HmsErrors.VisitClosed(visit.VisitNo);
        }

        if (visit.InBed)
        {
            return HmsErrors.Rule("in_bed", $"Discharge the patient of visit {visit.VisitNo} before billing (bed days are charged on discharge).");
        }

        var charges = await Store.ListAsync<Charge>(c => c.VisitId == visit.Id, cancellationToken);
        var payer = (await PayerAsync(visit.PayerCode, cancellationToken))!;
        if (charges.Sum(c => c.PayerShare) > 0 && payer.RequiresPreAuth && visit.PreAuthNo is null)
        {
            return HmsErrors.Rule("pre_auth_required", $"{payer.Name} needs a pre-authorisation number on visit {visit.VisitNo}.");
        }

        var patient = (await One<Patient>(p => p.Id == visit.PatientId, cancellationToken))!;
        var existing = await Store.ListAsync<VisitInvoice>(i => i.VisitId == visit.Id, cancellationToken);
        var standing = existing.Where(i => i.RejectedOn is null).ToDictionary(i => i.Party);
        foreach (var i in standing.Values)
        {
            // Only possible after a reopening: the other party's invoice was not rejected and stays as it is.
            if (charges.Sum(c => i.Party == BillParty.Patient ? c.PatientShare : c.PayerShare) != i.Amount)
            {
                return HmsErrors.Rule("invoice_stands", $"Invoice {i.InvoiceNumber} of {i.Amount:0.00} stands, so the charges for that party cannot change: reject it or credit it first.");
            }
        }

        foreach (var (party, name, share) in new[]
        {
            (BillParty.Patient, patient.FullName, (Func<Charge, decimal>)(c => c.PatientShare)),
            (BillParty.Payer, payer.Name, c => c.PayerShare),
        })
        {
            var (customer, reference) = (CustomerOf(party, patient, payer.Code), Reference(visit, party, existing));
            var lines = charges.Where(c => share(c) > 0).GroupBy(c => (c.Description, c.IncomeAccountCode))
                .Select(g => new ArInvoiceLineInput(g.Key.Description, g.Key.IncomeAccountCode, 1, g.Sum(share), null)).ToList();
            if (lines.Count == 0 || standing.ContainsKey(party))
            {
                continue;
            }

            var ensured = await customers.EnsureCustomerAsync(new(customer, name, o.CurrencyCode, o.ReceivableAccountCode), cancellationToken);
            if (ensured.IsFailure)
            {
                return ensured.Error;
            }

            string number;
            decimal amount;
            if (await receivables.FindInvoiceAsync(customer, reference, cancellationToken) is { } found)
            {
                (number, amount) = (found.Number, found.GrossTotal);
            }
            else
            {
                var description = party == BillParty.Patient
                    ? $"Visit {visit.VisitNo} - {patient.FullName} ({patient.PatientNo})"
                    : $"Claim: visit {visit.VisitNo} - {patient.FullName}, member {visit.MemberNo}{(visit.PreAuthNo is null ? string.Empty : $", pre-auth {visit.PreAuthNo}")}";
                var invoice = await receivables.CreateInvoiceAsync(new(customer, clock.Today, reference, description, lines, "hms"), cancellationToken);
                if (invoice.IsFailure)
                {
                    return invoice.Error;
                }

                (number, amount) = (invoice.Value.Number, invoice.Value.GrossTotal);
            }

            Store.Add(new VisitInvoice(visit.Id, party, payer.Code, number, amount, clock.Today));
            await unitOfWork.SaveChangesAsync(cancellationToken); // each invoice kept even if the next one fails
        }

        visit.Close(clock.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await BillDtoAsync(visit, charges, cancellationToken);
    }

    /// <summary>
    /// Opens a billed visit again when finance rejected an invoice of it. The rejected invoice stays on record; the next
    /// bill gets a new reference ("HMS-visitno-2"). An invoice that was not rejected stands and is not raised again.
    /// </summary>
    public async Task<Result<BillDto>> ReopenAsync(string visitNo, CancellationToken cancellationToken)
    {
        if (await VisitAsync(visitNo, cancellationToken) is not { } visit)
        {
            return HmsErrors.NotFound("Visit", visitNo);
        }

        var all = await Store.ListAsync<VisitInvoice>(i => i.VisitId == visit.Id, cancellationToken);
        var states = await StatesAsync(visit, all, cancellationToken);
        var rejected = all.Where(i => i.RejectedOn is null && states[i.Id] == InvoiceState.Rejected).ToList();
        if (visit.IsOpen || rejected.Count == 0)
        {
            return HmsErrors.Rule("nothing_rejected", $"Visit {visit.VisitNo} can be opened again only when it is billed and an invoice of it was rejected.");
        }

        var other = HmsErrors.Rule("open_visit", $"The patient of visit {visit.VisitNo} has another open visit: bill that one first.");
        if (await One<Visit>(v => v.PatientId == visit.PatientId && v.ClosedAt == null, cancellationToken) is not null)
        {
            return other;
        }

        rejected.ForEach(i => i.Reject(clock.Today));
        visit.Reopen();
        return await unitOfWork.TrySaveChangesAsync(cancellationToken)
            ? await BillDtoAsync(visit, await Store.ListAsync<Charge>(c => c.VisitId == visit.Id, cancellationToken), cancellationToken)
            : other;
    }

    private string CustomerOf(BillParty party, Patient patient, string payerCode) => party == BillParty.Patient ? patient.CustomerCode : options.Value.PayerPrefix + payerCode;

    /// <summary>The reference of the party's standing invoice, or of its next one: each rejected one before it counts.</summary>
    private static string Reference(Visit visit, BillParty party, IEnumerable<VisitInvoice> all)
    {
        var times = all.Count(i => i.Party == party && i.RejectedOn is not null) + 1;
        return $"HMS-{visit.VisitNo}{(party == BillParty.Payer ? "-C" : string.Empty)}{(times == 1 ? string.Empty : $"-{times}")}";
    }

    private async Task<Dictionary<Guid, InvoiceState>> StatesAsync(Visit visit, List<VisitInvoice> all, CancellationToken ct)
    {
        var states = new Dictionary<Guid, InvoiceState>();
        if (all.Count == 0)
        {
            return states;
        }

        var patient = (await One<Patient>(p => p.Id == visit.PatientId, ct))!;
        foreach (var i in all)
        {
            var found = i.RejectedOn is null ? await receivables.FindInvoiceAsync(CustomerOf(i.Party, patient, i.PayerCode), Reference(visit, i.Party, all), ct) : null;
            states[i.Id] = i.RejectedOn is not null || found is { Rejected: true } ? InvoiceState.Rejected : found is { Posted: true } ? InvoiceState.Approved : InvoiceState.Waiting;
        }

        return states;
    }

    public async Task<Result<BillDto>> GetBillAsync(string visitNo, CancellationToken cancellationToken) =>
        await VisitAsync(visitNo, cancellationToken) is { } visit
            ? await BillDtoAsync(visit, await Store.ListAsync<Charge>(c => c.VisitId == visit.Id, cancellationToken), cancellationToken)
            : HmsErrors.NotFound("Visit", visitNo);

    /// <summary>Payer invoices (claims) billed from..to, for one payer or all, optionally by status.</summary>
    public async Task<IReadOnlyList<ClaimDto>> ClaimsAsync(string? payerCode, DateOnly from, DateOnly to, ClaimStatus? status, CancellationToken cancellationToken)
    {
        var payer = string.IsNullOrWhiteSpace(payerCode) ? null : Norm(payerCode);
        var claims = await Store.ListAsync<VisitInvoice>(i => i.Party == BillParty.Payer && i.RejectedOn == null && i.BilledOn >= from && i.BilledOn <= to
            && (payer == null || i.PayerCode == payer) && (status == null || i.ClaimStatus == status), cancellationToken);
        var visitIds = claims.Select(c => c.VisitId).ToList();
        var visits = (await Store.ListAsync<Visit>(v => visitIds.Contains(v.Id), cancellationToken)).ToDictionary(v => v.Id);
        var patientIds = visits.Values.Select(v => v.PatientId).ToList();
        var patients = (await Store.ListAsync<Patient>(p => patientIds.Contains(p.Id), cancellationToken)).ToDictionary(p => p.Id);
        return [.. claims.Where(c => User.CanSeeOrgUnit(visits[c.VisitId].Branch)).OrderBy(c => c.PayerCode).ThenBy(c => c.BilledOn).Select(c =>
        {
            var v = visits[c.VisitId];
            var p = patients[v.PatientId];
            return new ClaimDto(c.PayerCode, v.VisitNo, p.PatientNo, p.FullName, v.MemberNo, v.PreAuthNo, c.InvoiceNumber, c.Amount, c.BilledOn, c.ClaimStatus, c.ClaimBatch, c.SubmittedOn);
        })];
    }

    /// <summary>Marks the payer's pending claims billed in the month as submitted under one batch reference.</summary>
    public async Task<Result<ClaimSubmissionDto>> SubmitClaimsAsync(SubmitClaimsRequest request, CancellationToken cancellationToken)
    {
        if (request.Month is < 1 or > 12 || request.Year is < 2000 or > 2100 || !HmsErrors.Text(request.Batch, 50))
        {
            return HmsErrors.Invalid("Claims: payer, year, month 1-12 and a batch reference up to 50 characters.");
        }

        var payer = Norm(request.PayerCode);
        var from = new DateOnly(request.Year, request.Month, 1);
        var to = from.AddMonths(1).AddDays(-1);
        var pending = await Store.ListAsync<VisitInvoice>(i => i.Party == BillParty.Payer && i.PayerCode == payer && i.ClaimStatus == ClaimStatus.Pending && i.RejectedOn == null
            && i.BilledOn >= from && i.BilledOn <= to, cancellationToken);
        if (pending.Count == 0)
        {
            return HmsErrors.NotFound("Pending claims", $"{payer} {request.Year:0000}-{request.Month:00}");
        }

        pending.ForEach(i => i.Submit(request.Batch.Trim(), clock.Today));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new ClaimSubmissionDto(request.Batch.Trim(), pending.Count, pending.Sum(i => i.Amount));
    }

    private async Task<BillDto> BillDtoAsync(Visit visit, List<Charge> charges, CancellationToken ct)
    {
        var invoices = await Store.ListAsync<VisitInvoice>(i => i.VisitId == visit.Id, ct);
        var states = await StatesAsync(visit, invoices, ct);
        return new(visit.VisitNo, charges.Sum(c => c.Amount), charges.Sum(c => c.PayerShare), charges.Sum(c => c.PatientShare),
            [.. invoices.OrderBy(i => i.Party).ThenBy(i => i.InvoiceNumber)
                .Select(i => new VisitInvoiceDto(i.Party, i.PayerCode, i.InvoiceNumber, i.Amount, i.BilledOn, i.ClaimStatus, i.ClaimBatch, states[i.Id]))]);
    }
}
