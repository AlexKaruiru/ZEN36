using Microsoft.Extensions.Options;
using Zen36.Modules.Healthcare.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;

namespace Zen36.Modules.Healthcare.Application;

public sealed record HospitalChoiceDto(string Code, string Name);

public sealed record HospitalAccountDto(string Code, string Name, string Type);

/// <summary>An item the pharmacy store can hold, and how much of it is there.</summary>
public sealed record HospitalItemDto(string Code, string Name, string Unit, decimal Quantity);

public sealed record HospitalChoicesDto(
    bool BillingReady, bool PharmacyReady, string? CurrencyCode, IReadOnlyList<HospitalChoiceDto> Users, IReadOnlyList<HospitalChoiceDto> Branches,
    IReadOnlyList<HospitalAccountDto> IncomeAccounts, IReadOnlyList<HospitalItemDto> Items);

public sealed record UpdatePayerRequest(string Name, decimal CoPayPercent, bool RequiresPreAuth, bool IsActive);

public sealed record UpdateWardRequest(string Name, int BedCount, string BedServiceCode);

public sealed record UpdatePatientRequest(string FirstName, string LastName, string Gender, DateOnly? DateOfBirth = null, string? NationalId = null, string? Phone = null,
    string? NextOfKinName = null, string? NextOfKinPhone = null);

/// <param name="Diagnosis">The primary one; null for users without clinical access.</param>
public sealed record PatientVisitDto(string VisitNo, VisitType Type, VisitStage Stage, string PayerCode, DateTimeOffset StartedAt, DateTimeOffset? ClosedAt, string? Diagnosis);

public sealed record InpatientDto(string VisitNo, string PatientNo, string PatientName, string Gender, string WardCode, string WardName, string BedNo, DateTimeOffset AdmittedAt, int Nights,
    int PendingOrders);

public sealed record BilledVisitDto(string VisitNo, string PatientNo, string PatientName, string PayerCode, DateTimeOffset ClosedAt, decimal Total, decimal PatientAmount, decimal PayerAmount);

/// <summary>What the hospital screens need besides the daily work: lists to choose from, visit history, who is in which bed, and billed visits.</summary>
public sealed class HospitalDeskService(IHospitalRepository store, ICurrentUser currentUser, IClock clock, IUserDirectory users, IOrganisation organisation, IAccountList accounts,
    IStockOnHand stock, IOptions<HealthcareOptions> options) : HospitalServiceBase(store, currentUser)
{
    public async Task<HospitalChoicesDto> ChoicesAsync(CancellationToken ct)
    {
        var o = options.Value;
        var setsUp = User.HasPermission("hms.setup.manage");
        var opensVisits = User.HasPermission("hms.patients.manage") || User.HasPermission("hms.appointments");
        var drugs = !string.IsNullOrWhiteSpace(o.PharmacyWarehouseCode) && (setsUp || User.HasPermission("hms.pharmacy") || User.HasPermission("hms.clinical"));
        return new(
            !string.IsNullOrWhiteSpace(o.CurrencyCode) && !string.IsNullOrWhiteSpace(o.ReceivableAccountCode),
            !string.IsNullOrWhiteSpace(o.PharmacyWarehouseCode) && !string.IsNullOrWhiteSpace(o.DrugCostAccountCode),
            HmsErrors.Opt(o.CurrencyCode),
            User.HasPermission("hms.appointments") ? [.. (await users.ListActiveAsync(ct)).Select(u => new HospitalChoiceDto(u.UserName, u.DisplayName))] : [],
            setsUp || opensVisits
                ? [.. (await organisation.ListAsync(ct)).Where(u => u is { IsActive: true, Kind: "Branch" or "Company" } && User.CanSeeOrgUnit(u.Code)).OrderBy(u => u.Name).Select(u => new HospitalChoiceDto(u.Code, u.Name))]
                : [],
            setsUp ? [.. (await accounts.ListActiveAsync(ct)).Where(a => a.Type == "Income").Select(a => new HospitalAccountDto(a.Code, a.Name, a.Type))] : [],
            drugs ? [.. (await stock.ListAsync(o.PharmacyWarehouseCode, ct)).Select(i => new HospitalItemDto(i.ItemCode, i.ItemName, i.Unit, i.Quantity))] : []);
    }

    public async Task<Result<IReadOnlyList<PatientVisitDto>>> VisitsOfAsync(string patientNo, CancellationToken ct)
    {
        if (await PatientAsync(patientNo, ct) is not { } patient)
        {
            return HmsErrors.NotFound("Patient", patientNo);
        }

        var visits = (await Store.ListAsync<Visit>(v => v.PatientId == patient.Id, ct)).Where(v => User.CanSeeOrgUnit(v.Branch)).OrderByDescending(v => v.StartedAt).ToList();
        var ids = visits.Select(v => v.Id).ToList();
        var diagnoses = User.HasPermission("hms.clinical")
            ? (await Store.ListAsync<Diagnosis>(d => ids.Contains(d.VisitId) && d.IsPrimary, ct)).ToDictionary(d => d.VisitId, d => $"{d.Icd10Code} {d.Description}")
            : [];
        return visits.Select(v => new PatientVisitDto(v.VisitNo, v.Type, v.Stage, v.PayerCode, v.StartedAt, v.ClosedAt, diagnoses.GetValueOrDefault(v.Id))).ToList();
    }

    public async Task<IReadOnlyList<InpatientDto>> InpatientsAsync(CancellationToken ct)
    {
        var visits = (await Store.ListAsync<Visit>(v => v.AdmittedAt != null && v.DischargedAt == null, ct)).Where(v => User.CanSeeOrgUnit(v.Branch)).ToList();
        var ids = visits.Select(v => v.Id).ToList();
        var wards = (await Store.ListAsync<Ward>(null, ct)).ToDictionary(w => w.Id);
        var patients = await PatientsOfAsync(visits, ct);
        var pending = (await Store.ListAsync<ClinicalOrder>(o => ids.Contains(o.VisitId) && (o.Status == OrderStatus.Ordered || o.Status == OrderStatus.Resulted), ct))
            .GroupBy(o => o.VisitId).ToDictionary(g => g.Key, g => g.Count());
        return [.. visits.Select(v =>
        {
            var (p, w) = (patients[v.PatientId], wards[v.WardId!.Value]);
            return new InpatientDto(v.VisitNo, p.PatientNo, p.FullName, p.Gender, w.Code, w.Name, v.BedNo!, v.AdmittedAt!.Value, v.BedDays(clock.Today), pending.GetValueOrDefault(v.Id));
        }).OrderBy(i => i.WardName).ThenBy(i => int.TryParse(i.BedNo, out var n) ? n : 0)];
    }

    /// <summary>Visits closed from..to with what was charged; one without charges has no invoices.</summary>
    public async Task<IReadOnlyList<BilledVisitDto>> BilledAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var (first, last) = (new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), new DateTimeOffset(to.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddDays(1));
        var visits = (await Store.ListAsync<Visit>(v => v.ClosedAt != null && v.ClosedAt >= first && v.ClosedAt < last, ct)).Where(v => User.CanSeeOrgUnit(v.Branch)).ToList();
        var ids = visits.Select(v => v.Id).ToList();
        var patients = await PatientsOfAsync(visits, ct);
        var invoices = (await Store.ListAsync<VisitInvoice>(i => ids.Contains(i.VisitId), ct)).ToLookup(i => i.VisitId);
        return [.. visits.OrderByDescending(v => v.ClosedAt).Select(v =>
        {
            decimal Of(BillParty party) => invoices[v.Id].Where(i => i.Party == party && i.RejectedOn is null).Sum(i => i.Amount);
            return new BilledVisitDto(v.VisitNo, patients[v.PatientId].PatientNo, patients[v.PatientId].FullName, v.PayerCode, v.ClosedAt!.Value,
                Of(BillParty.Patient) + Of(BillParty.Payer), Of(BillParty.Patient), Of(BillParty.Payer));
        })];
    }

    private async Task<Dictionary<Guid, Patient>> PatientsOfAsync(List<Visit> visits, CancellationToken ct)
    {
        var ids = visits.Select(v => v.PatientId).Distinct().ToList();
        return (await Store.ListAsync<Patient>(p => ids.Contains(p.Id), ct)).ToDictionary(p => p.Id);
    }
}
