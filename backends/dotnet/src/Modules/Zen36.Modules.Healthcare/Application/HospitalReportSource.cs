using Zen36.Modules.Healthcare.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Reporting;

namespace Zen36.Modules.Healthcare.Application;

/// <summary>Bed census, revenue by department, top diagnoses, claims and drug usage for the rpt catalogue.</summary>
public sealed class HospitalReportSource(IHospitalRepository store, HospitalSetupService setup, HospitalBillingService billing, ICurrentUser currentUser) : IReportSource
{
    public const string Permission = "hms.reports.view";

    private static readonly ReportParameter From = new("from", "From", ReportParameterType.Date, Required: true);

    private static readonly ReportParameter To = new("to", "To", ReportParameterType.Date, Required: true);

    private static ReportColumn Num(string key, string label) => new(key, label, ReportColumnType.Number);

    private static ReportColumn Money(string key, string label) => new(key, label, ReportColumnType.Money);

    public IReadOnlyList<ReportDefinition> Reports { get; } =
    [
        new("hms.census", "Bed census", "hms", Permission, "Beds, patients in bed and occupancy per ward now.", [],
            [new("ward", "Ward"), new("name", "Name"), Num("beds", "Beds"), Num("occupied", "In bed"), Num("free", "Free"), Num("occupancy", "Occupancy %")]),
        new("hms.revenue", "Revenue by department", "hms", Permission, "Charges between two days per department, split between payers and patients.", [From, To],
            [new("department", "Department"), Money("charges", "Charges"), Money("payer", "Payers"), Money("patient", "Patients"), Money("total", "Total")]),
        new("hms.top_diagnoses", "Top diagnoses", "hms", Permission, "Most frequent diagnoses (ICD-10) of visits started between two days.", [From, To],
            [Num("rank", "Rank"), new("code", "ICD-10"), new("description", "Description"), Num("visits", "Visits")]),
        new("hms.claims", "Claims", "hms", Permission, "Payer invoices billed between two days, with status and batch.",
            [From, To, new("payer", "Payer", ReportParameterType.Text)],
            [new("payer", "Payer"), new("visit", "Visit"), new("patient", "Patient"), new("member", "Member no"), new("preAuth", "Pre-auth"), new("invoice", "Invoice"),
                Money("amount", "Amount"), new("billed", "Billed", ReportColumnType.Date), new("status", "Status"), new("batch", "Batch")]),
        new("hms.drug_usage", "Drug usage", "hms", Permission, "Drugs dispensed between two days.", [From, To],
            [new("code", "Service"), new("item", "Item"), new("name", "Drug"), Num("orders", "Dispensings"), Num("quantity", "Quantity")]),
    ];

    public async Task<Result<ReportDataset>> RunAsync(string code, ReportArgs args, CancellationToken cancellationToken)
    {
        if (code == "hms.census")
        {
            var wards = await setup.ListWardsAsync(cancellationToken);
            return new ReportDataset([.. wards.Select(w => (IReadOnlyList<object?>)[w.Code, w.Name, w.BedCount, w.Occupied, w.Free,
                decimal.Round(100m * w.Occupied / w.BedCount, 1, MidpointRounding.AwayFromZero)])], [null, null, wards.Sum(w => w.BedCount), wards.Sum(w => w.Occupied), wards.Sum(w => w.Free), null]);
        }

        var from = args.Date("from")!.Value;
        var to = args.Date("to")!.Value;
        switch (code)
        {
            case "hms.revenue":
                var charges = await store.ListAsync<Charge>(c => c.ChargedOn >= from && c.ChargedOn <= to, cancellationToken);
                var rows = charges.GroupBy(c => c.Department).OrderBy(g => g.Key)
                    .Select(g => (IReadOnlyList<object?>)[g.Key.ToString(), g.Count(), g.Sum(c => c.PayerShare), g.Sum(c => c.PatientShare), g.Sum(c => c.Amount)]).ToList();
                return new ReportDataset(rows, [null, charges.Count, charges.Sum(c => c.PayerShare), charges.Sum(c => c.PatientShare), charges.Sum(c => c.Amount)]);
            case "hms.top_diagnoses":
                var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                var visits = (await store.ListAsync<Visit>(v => v.StartedAt >= start && v.StartedAt < end, cancellationToken)).Where(v => currentUser.CanSeeOrgUnit(v.Branch)).Select(v => v.Id).ToList();
                var top = (await store.ListAsync<Diagnosis>(d => visits.Contains(d.VisitId), cancellationToken)).GroupBy(d => d.Icd10Code)
                    .Select(g => (Code: g.Key, g.First().Description, Count: g.Select(d => d.VisitId).Distinct().Count())).OrderByDescending(x => x.Count).ThenBy(x => x.Code).Take(50).ToList();
                return new ReportDataset([.. top.Select((x, i) => (IReadOnlyList<object?>)[i + 1, x.Code, x.Description, x.Count])]);
            case "hms.claims":
                var claims = await billing.ClaimsAsync(args.Text("payer"), from, to, null, cancellationToken);
                return new ReportDataset([.. claims.Select(c => (IReadOnlyList<object?>)[c.PayerCode, c.VisitNo, c.PatientName, c.MemberNo, c.PreAuthNo, c.InvoiceNumber, c.Amount, c.BilledOn,
                    c.Status.ToString(), c.Batch])], [null, null, null, null, null, null, claims.Sum(c => c.Amount), null, null, null]);
            default:
                var startAt = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                var endAt = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                var dispensed = await store.ListAsync<ClinicalOrder>(o => o.Status == OrderStatus.Dispensed && o.ResultAt >= startAt && o.ResultAt < endAt, cancellationToken);
                var ids = dispensed.Select(o => o.ServiceId).Distinct().ToList();
                var drugs = (await store.ListAsync<MedicalService>(s => ids.Contains(s.Id), cancellationToken)).ToDictionary(s => s.Id);
                return new ReportDataset([.. dispensed.GroupBy(o => o.ServiceId).OrderByDescending(g => g.Sum(o => o.Quantity))
                    .Select(g => (IReadOnlyList<object?>)[drugs[g.Key].Code, drugs[g.Key].ItemCode, drugs[g.Key].Name, g.Count(), g.Sum(o => o.Quantity)])]);
        }
    }
}
