using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Zen36.Modules.Healthcare;
using Zen36.Modules.Healthcare.Application;
using Zen36.Modules.Healthcare.Domain;
using Zen36.Modules.Identity.Contracts;
using Zen36.Modules.Inventory.Contracts;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;
using Zen36.SharedKernel.Reporting;

namespace Zen36.UnitTests.Healthcare;

/// <summary>
/// Hospital pack with in-memory fakes: an insured outpatient through triage, consultation, lab, pharmacy and billing
/// split between insurer and patient, claims; an inpatient with pre-authorisation, wards and bed days; appointments.
/// Today is 10 March 2027. SQL guards need PostgreSQL (TEST_LOG).
/// </summary>
public sealed class HealthcareTests
{
    private readonly Store store = new();
    private readonly Ledger ledger = new();
    private readonly Stock stock = new();
    private readonly Clock clock = new();
    private readonly User user = new() { Name = "nurse" };
    private readonly HealthcareOptions options = new() { CurrencyCode = "KES", ReceivableAccountCode = "1120" };

    private static CancellationToken Ct => CancellationToken.None;

    private HospitalSetupService Setup => new(store, store, user, Options.Create(options));

    private CareService Care => new(store, store, user, clock, stock, Options.Create(options));

    private HospitalBillingService Billing => new(store, store, user, clock, ledger, ledger, Options.Create(options));

    private HospitalDeskService Desk => new(store, user, clock, new Lists(), new Lists(), new Lists(), new Lists(), Options.Create(options));

    private static T Ok<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        return result.Value;
    }

    private async Task SetUpAsync()
    {
        var s = Setup;
        Ok(await s.CreatePayerAsync(new("INS", "Jubilee Health", PayerKind.Insurer, 10), Ct));
        Ok(await s.CreatePayerAsync(new("SHA", "Social Health Authority", PayerKind.Scheme, 0, RequiresPreAuth: true), Ct));
        Assert.Equal("hms.invalid", (await s.CreatePayerAsync(new("CASH2", "Cash", PayerKind.Cash, 5), Ct)).Error.Code);
        Ok(await s.CreateServiceAsync(new("CONS", "Consultation", Department.Consultation, "4200", 1_000), Ct));
        Ok(await s.CreateServiceAsync(new("FBC", "Full blood count", Department.Laboratory, "4210", 800), Ct));
        Ok(await s.CreateServiceAsync(new("XRAY", "Chest X-ray", Department.Imaging, "4220", 2_500), Ct));
        Ok(await s.CreateServiceAsync(new("PCM", "Paracetamol 500mg", Department.Pharmacy, "4230", 10, "PCM500"), Ct));
        Assert.Equal("hms.invalid", (await s.CreateServiceAsync(new("AMOX", "Amoxicillin", Department.Pharmacy, "4230", 20), Ct)).Error.Code); // no item
        Ok(await s.CreateServiceAsync(new("BED", "General ward bed day", Department.Ward, "4240", 3_000), Ct));
        Ok(await s.SetPayerPriceAsync("FBC", new("INS", 700), Ct));
        Ok(await s.SetPayerPriceAsync("XRAY", new("INS", null, Excluded: true), Ct));
        Ok(await s.SetPayerPriceAsync("BED", new("SHA", 2_500), Ct));
        Ok(await s.CreateWardAsync(new("MW", "Male ward", "M", 2, "BED"), Ct));
        Ok(await s.CreateWardAsync(new("FW", "Female ward", "F", 10, "BED"), Ct));
    }

    [Fact]
    public async Task Insured_outpatient_from_triage_to_a_split_bill_and_a_claim()
    {
        await SetUpAsync();
        Ok(await Care.RegisterPatientAsync(new("P001", "Wanjiru", "Kamau", "F", new(1990, 5, 1), "12345678", "0711000000"), Ct));
        Ok(await Care.SetCoverAsync("P001", new("INS", "M-1", new(2027, 12, 31)), Ct));
        Assert.Equal("hms.no_cover", (await Care.OpenVisitAsync(new("P001", "SHA"), Ct)).Error.Code);
        var visit = Ok(await Care.OpenVisitAsync(new("P001", "INS"), Ct));
        Assert.Equal(("V270310-0001", "M-1", VisitStage.Triage), (visit.VisitNo, visit.MemberNo, visit.Stage));
        Assert.Equal("hms.visit_open", (await Care.OpenVisitAsync(new("P001"), Ct)).Error.Code);
        Assert.Single(await Care.SearchPatientsAsync("wanj", Ct));

        var no = visit.VisitNo;
        Assert.Equal("hms.invalid", (await Care.TakeVitalsAsync(no, new(TemperatureC: 50), Ct)).Error.Code);
        visit = Ok(await Care.TakeVitalsAsync(no, new(TemperatureC: 38.4m, Pulse: 96, Systolic: 120, Diastolic: 80, WeightKg: 70, HeightCm: 170), Ct));
        Assert.Equal((VisitStage.Consultation, 24.2m), (visit.Stage, visit.Vitals.Single().Bmi));
        user.Name = "drmwangi";
        Ok(await Care.AddNoteAsync(no, new(NoteKind.Complaint, "Fever and headache for 3 days"), Ct));
        Assert.Equal("hms.invalid", (await Care.AddDiagnosisAsync(no, new("54", "Bad code"), Ct)).Error.Code);
        Ok(await Care.AddDiagnosisAsync(no, new("B54", "Malaria, unspecified"), Ct));
        visit = Ok(await Care.AddDiagnosisAsync(no, new("J45.9", "Asthma", Primary: true), Ct));
        Assert.Equal(["J45.9"], visit.Diagnoses.Where(d => d.Primary).Select(d => d.Icd10Code));

        var cons = Ok(await Care.OrderAsync(no, new("CONS"), Ct));
        Ok(await Care.DoneAsync(cons.Id, Ct));
        var fbc = Ok(await Care.OrderAsync(no, new("FBC"), Ct));
        var xray = Ok(await Care.OrderAsync(no, new("XRAY"), Ct));
        var pcm = Ok(await Care.OrderAsync(no, new("PCM", 20, "2 tablets 3 times a day for 3 days"), Ct));
        Assert.Equal("hms.invalid", (await Care.OrderAsync(no, new("BED"), Ct)).Error.Code); // bed days come from discharge
        Assert.Equal(VisitStage.Pharmacy, Ok(await Care.GetVisitAsync(no, Ct)).Stage);
        Assert.Equal("FBC", Assert.Single(await Care.WorklistAsync(Department.Laboratory, Ct)).ServiceCode);

        user.Name = "labtech";
        Assert.Equal("hms.order_state", (await Care.VerifyAsync(fbc.Id, Ct)).Error.Code);
        Ok(await Care.RecordResultAsync(fbc.Id, new("Hb 10.2 g/dL, WBC 11.5", Abnormal: true), Ct));
        Assert.Equal("hms.same_person", (await Care.VerifyAsync(fbc.Id, Ct)).Error.Code);
        user.Name = "pathologist";
        Assert.Equal(OrderStatus.Verified, Ok(await Care.VerifyAsync(fbc.Id, Ct)).Status);
        Assert.Empty(await Care.WorklistAsync(Department.Laboratory, Ct));
        Ok(await Care.CancelOrderAsync(xray.Id, Ct)); // its charge goes too

        user.Name = "pharmacist";
        Assert.Equal("hms.pharmacy_not_configured", (await Care.DispenseAsync(pcm.Id, Ct)).Error.Code);
        (options.PharmacyWarehouseCode, options.DrugCostAccountCode) = ("PHARM", "5100");
        var extra = Ok(await Care.OrderAsync(no, new("PCM", 10), Ct));
        stock.Refuse = "Not enough stock of PCM500 in PHARM";
        Assert.Equal("hms.not_dispensed", (await Care.DispenseAsync(extra.Id, Ct)).Error.Code);
        Ok(await Care.CancelOrderAsync(extra.Id, Ct));
        stock.Refuse = null;
        Assert.Equal(OrderStatus.Dispensed, Ok(await Care.DispenseAsync(pcm.Id, Ct)).Status);
        var issued = stock.Issued.Last();
        Assert.Equal(($"hms:disp:{pcm.Id}", "PHARM", "5100", 20m), (issued.SourceKey, issued.WarehouseCode, issued.ContraAccountCode, issued.Lines.Single().Quantity));

        // Consultation 1,000 (insurer 900), FBC at the insurer's 700 (630), paracetamol 200 (180); the X-ray was cancelled.
        visit = Ok(await Care.GetVisitAsync(no, Ct));
        Assert.Equal((1_900m, 1_710m, 190m), (visit.Total, visit.PayerTotal, visit.PatientTotal));

        options.ReceivableAccountCode = "";
        Assert.Equal("hms.billing_not_configured", (await Billing.BillAsync(no, Ct)).Error.Code);
        options.ReceivableAccountCode = "1120";
        var bill = Ok(await Billing.BillAsync(no, Ct));
        Assert.Equal([(BillParty.Patient, 190m), (BillParty.Payer, 1_710m)], bill.Invoices.Select(i => (i.Party, i.Amount)));
        Assert.Equal(["PP001", "PY-INS"], ledger.Customers);
        Assert.Equal($"HMS-{no}-C", ledger.Invoices[1].Reference);
        Assert.Equal("hms.visit_closed", (await Billing.BillAsync(no, Ct)).Error.Code);

        // Finance rejects the claim: the visit opens again; the patient's invoice stands, so only the claim is raised anew.
        Assert.Equal("hms.nothing_rejected", (await Billing.ReopenAsync(no, Ct)).Error.Code);
        ledger.Existing[$"HMS-{no}-C"] = new(Guid.NewGuid(), "INV-002", 1_710m, false, true);
        Assert.Equal(InvoiceState.Rejected, Ok(await Billing.ReopenAsync(no, Ct)).Invoices[1].State);
        Assert.Empty(await Billing.ClaimsAsync("INS", new(2027, 3, 1), new(2027, 3, 31), null, Ct));
        bill = Ok(await Billing.BillAsync(no, Ct));
        Assert.Equal([InvoiceState.Waiting, InvoiceState.Rejected, InvoiceState.Waiting], bill.Invoices.Select(i => i.State));
        Assert.Equal(($"HMS-{no}-C-2", 3), (ledger.Invoices[^1].Reference, ledger.Invoices.Count));
        Assert.Equal("hms.visit_closed", (await Care.AddNoteAsync(no, new(NoteKind.Progress, "late"), Ct)).Error.Code);

        var claims = await Billing.ClaimsAsync("INS", new(2027, 3, 1), new(2027, 3, 31), ClaimStatus.Pending, Ct);
        Assert.Equal(("P001", "M-1", 1_710m), (claims.Single().PatientNo, claims.Single().MemberNo, claims.Single().Amount));
        Assert.Equal((1, 1_710m), Ok(await Billing.SubmitClaimsAsync(new("INS", 2027, 3, "JUB-2027-03"), Ct)) is var sub ? (sub.Claims, sub.Amount) : default);
        Assert.Equal("hms.not_found", (await Billing.SubmitClaimsAsync(new("INS", 2027, 3, "again"), Ct)).Error.Code);

        var reports = new HospitalReportSource(store, Setup, Billing, user);
        var revenue = Ok(await reports.RunAsync("hms.revenue", Args(("from", new DateOnly(2027, 3, 1)), ("to", new DateOnly(2027, 3, 31))), Ct));
        Assert.Equal(1_900m, revenue.Totals![4]);
        var drugs = Ok(await reports.RunAsync("hms.drug_usage", Args(("from", new DateOnly(2027, 3, 1)), ("to", new DateOnly(2027, 3, 31))), Ct));
        Assert.Equal(20m, drugs.Rows.Single()[4]);
    }

    [Fact]
    public async Task Inpatient_with_pre_authorisation_bed_days_and_appointments()
    {
        await SetUpAsync();
        Ok(await Care.RegisterPatientAsync(new("P002", "Otieno", "Ouma", "M"), Ct));
        Ok(await Care.RegisterPatientAsync(new("P003", "Baraka", "Mutua", "M"), Ct));
        Ok(await Care.RegisterPatientAsync(new("P004", "Juma", "Ali", "M"), Ct));
        Ok(await Care.SetCoverAsync("P002", new("SHA", "SHA-77"), Ct));

        var at = new DateTimeOffset(2027, 3, 11, 9, 0, 0, TimeSpan.Zero);
        var booked = Ok(await Care.BookAsync(new("P003", "Dr Achieng", at, 30, "Review"), Ct));
        Assert.Equal("hms.slot_taken", (await Care.BookAsync(new("P004", "Dr Achieng", at.AddMinutes(15), 30), Ct)).Error.Code);
        Ok(await Care.BookAsync(new("P004", "Dr Achieng", at.AddMinutes(30), 30), Ct));
        Assert.Equal("hms.invalid", (await Care.BookAsync(new("P004", "Dr Achieng", at.AddDays(-2), 30), Ct)).Error.Code);
        Assert.Equal(2, Ok(await Care.AppointmentsAsync(new(2027, 3, 11), null, "dr achieng", Ct)).Count);
        Assert.Empty(Ok(await Care.AppointmentsAsync(new(2027, 3, 12), new(2027, 3, 31), null, Ct)));
        Assert.Equal(2, Ok(await Care.AppointmentsAsync(new(2027, 3, 1), new(2027, 4, 4), null, Ct)).Count);
        Assert.Equal("hms.invalid", (await Care.AppointmentsAsync(new(2027, 3, 11), new(2027, 3, 10), null, Ct)).Error.Code);
        Assert.Equal("hms.invalid", (await Care.AppointmentsAsync(new(2027, 3, 1), new(2027, 5, 2), null, Ct)).Error.Code);
        var arrived = Ok(await Care.ArriveAsync(booked.Id, null, Ct));
        Assert.Equal(AppointmentStatus.Arrived, arrived.Status);
        Assert.Equal("CASH", Ok(await Care.GetVisitAsync(arrived.VisitNo!, Ct)).PayerCode); // cash payer made on first use

        var visit = Ok(await Care.OpenVisitAsync(new("P002", "SHA"), Ct));
        Assert.Equal("hms.invalid", (await Care.AdmitAsync(visit.VisitNo, new("FW"), Ct)).Error.Code); // female ward
        Assert.Equal("1", Ok(await Care.AdmitAsync(visit.VisitNo, new("MW"), Ct)).BedNo);
        var other = Ok(await Care.OpenVisitAsync(new("P004"), Ct));
        Assert.Equal("hms.invalid", (await Care.AdmitAsync(other.VisitNo, new("MW", "1"), Ct)).Error.Code); // bed taken
        Assert.Equal("2", Ok(await Care.AdmitAsync(other.VisitNo, new("MW"), Ct)).BedNo);
        Assert.Equal("hms.ward_full", (await Care.AdmitAsync(arrived.VisitNo!, new("MW"), Ct)).Error.Code);
        Assert.Equal(VisitStage.Ward, Assert.Single(await Care.QueueAsync(VisitStage.Ward, Ct), q => q.PatientNo == "P002").Stage);
        Assert.Equal("hms.invalid", (await Care.MoveAsync(visit.VisitNo, VisitStage.Pharmacy, Ct)).Error.Code);

        Assert.Equal("hms.in_bed", (await Billing.BillAsync(visit.VisitNo, Ct)).Error.Code);
        clock.Now = clock.Now.AddDays(3);
        var discharged = Ok(await Care.DischargeAsync(visit.VisitNo, Ct));
        Assert.Equal((3m, 2_500m, 7_500m, 0m), (discharged.Charges.Single().Quantity, discharged.Charges.Single().UnitPrice, discharged.PayerTotal, discharged.PatientTotal));
        Assert.Equal("hms.pre_auth_required", (await Billing.BillAsync(visit.VisitNo, Ct)).Error.Code);
        Ok(await Care.SetPreAuthAsync(visit.VisitNo, "PA-1", Ct));
        var bill = Ok(await Billing.BillAsync(visit.VisitNo, Ct));
        Assert.Equal((BillParty.Payer, 7_500m), (bill.Invoices.Single().Party, bill.Invoices.Single().Amount)); // nothing for the patient

        var census = Ok(await new HospitalReportSource(store, Setup, Billing, user).RunAsync("hms.census", Args(), Ct));
        Assert.Equal(new object?[] { "MW", "Male ward", 2, 1, 1, 50.0m }, census.Rows.Single(r => (string)r[0]! == "MW"));
    }

    [Fact]
    public async Task Medical_record_only_for_clinicians_whichever_call_returns_the_visit()
    {
        await SetUpAsync();
        var patient = Ok(await Care.RegisterPatientAsync(new(null, "Otieno", "Ouma", "M", NationalId: "A1"), Ct));
        var no = Ok(await Care.OpenVisitAsync(new(patient.PatientNo), Ct)).VisitNo;
        Ok(await Care.TakeVitalsAsync(no, new(Pulse: 80), Ct));
        Ok(await Care.AddNoteAsync(no, new(NoteKind.Complaint, "Private"), Ct));
        Ok(await Care.AddDiagnosisAsync(no, new("B54", "Malaria"), Ct));
        Ok(await Care.OrderAsync(no, new("FBC"), Ct));

        user.Permissions = ["hms.patients.view"];
        var seen = Ok(await Care.MoveAsync(no, VisitStage.Triage, Ct)); // moving gave the whole record before
        Assert.Equal((0, 0, 0, 0, 0, 0m, 1), (seen.Vitals.Count, seen.Notes.Count, seen.Diagnoses.Count, seen.Orders.Count, seen.Charges.Count, seen.Total, seen.PendingOrders));
        Assert.Null(Ok(await Desk.VisitsOfAsync(patient.PatientNo, Ct)).Single().Diagnosis);
        var choices = await Desk.ChoicesAsync(Ct);
        Assert.Equal((0, 0, 0, 0), (choices.Users.Count, choices.Branches.Count, choices.IncomeAccounts.Count, choices.Items.Count));

        user.Permissions = ["hms.billing"];
        seen = Ok(await Care.GetVisitAsync(no, Ct));
        Assert.Equal((0, 0, 1, 800m), (seen.Vitals.Count, seen.Orders.Count, seen.Charges.Count, seen.Total));
        user.Permissions = ["hms.triage"];
        seen = Ok(await Care.GetVisitAsync(no, Ct));
        Assert.Equal((1, 0, 0), (seen.Vitals.Count, seen.Notes.Count, seen.Charges.Count));
        user.Permissions = null;
        Assert.Equal("B54 Malaria", Ok(await Desk.VisitsOfAsync(patient.PatientNo, Ct)).Single().Diagnosis);
    }

    [Fact]
    public async Task Patients_get_a_number_and_corrections_and_nobody_twice()
    {
        await SetUpAsync();
        Assert.Equal("P0001", Ok(await Care.RegisterPatientAsync(new(" ", "Ann", "Mora", "F", NationalId: "123a"), Ct)).PatientNo);
        Assert.Equal("P0002", Ok(await Care.RegisterPatientAsync(new(null, "Ben", "Okoth", "M"), Ct)).PatientNo);
        Assert.Equal("hms.exists", (await Care.RegisterPatientAsync(new(null, "Anne", "Mora", "F", NationalId: "123A"), Ct)).Error.Code);
        Assert.Equal("hms.exists", (await Care.UpdatePatientAsync("P0002", new("Ben", "Okoth", "M", NationalId: "123A"), Ct)).Error.Code);
        Assert.Equal("hms.invalid", (await Care.UpdatePatientAsync("P0001", new("", "Mora", "F"), Ct)).Error.Code);
        var changed = Ok(await Care.UpdatePatientAsync("P0001", new("Anna", "Mora", "F", NationalId: "123A", Phone: "0722"), Ct));
        Assert.Equal(("Anna Mora", "0722", "PP0001"), (changed.Name, changed.Phone, changed.CustomerCode));
        Assert.Equal(["P0002", "P0001"], (await Care.SearchPatientsAsync("", Ct)).Select(p => p.PatientNo)); // nothing typed: the latest first
        Assert.Equal("P0001", Assert.Single(await Care.SearchPatientsAsync("0722", Ct)).PatientNo);
    }

    [Fact]
    public async Task Payers_and_wards_change_and_the_desk_sees_beds_and_billed_visits()
    {
        await SetUpAsync();
        Ok(await Care.RegisterPatientAsync(new("P1", "Ann", "Mora", "F"), Ct));
        Ok(await Care.SetCoverAsync("P1", new("INS", "M-1"), Ct));
        var booked = Ok(await Care.BookAsync(new("P1", "drmwangi", clock.Now.AddHours(1), 30), Ct));
        var visit = Ok(await Care.ArriveAsync(booked.Id, "INS", Ct)).VisitNo!;
        Assert.Equal("INS", Ok(await Care.GetVisitAsync(visit, Ct)).PayerCode);

        Assert.Equal("hms.invalid", (await Setup.UpdatePayerAsync("INS", new("Jubilee", 101, false, true), Ct)).Error.Code);
        Assert.False(Ok(await Setup.UpdatePayerAsync("ins", new("Jubilee", 20, true, false), Ct)).IsActive);
        Assert.Equal("hms.not_found", (await Care.SetCoverAsync("P1", new("INS", "M-2"), Ct)).Error.Code); // not in use any more

        Ok(await Care.AdmitAsync(visit, new("FW", "7"), Ct));
        Assert.Equal("hms.bed_in_use", (await Setup.UpdateWardAsync("FW", new("Female ward", 6, "BED"), Ct)).Error.Code);
        Assert.Equal("hms.not_found", (await Setup.UpdateWardAsync("FW", new("Female ward", 8, "CONS"), Ct)).Error.Code);
        Assert.Equal((8, 1, 7), Ok(await Setup.UpdateWardAsync("FW", new("Women", 8, "BED"), Ct)) is var w ? (w.BedCount, w.Occupied, w.Free) : default);
        var inBed = Assert.Single(await Desk.InpatientsAsync(Ct));
        Assert.Equal(("P1", "Women", "7", 1), (inBed.PatientNo, inBed.WardName, inBed.BedNo, inBed.Nights));

        Ok(await Care.DischargeAsync(visit, Ct));
        Ok(await Care.SetPreAuthAsync(visit, "PA-1", Ct));
        Ok(await Billing.BillAsync(visit, Ct));
        Assert.Empty(await Desk.InpatientsAsync(Ct));
        var billed = Assert.Single(await Desk.BilledAsync(((IClock)clock).Today, ((IClock)clock).Today, Ct));
        Assert.Equal((3_000m, 600m, 2_400m), (billed.Total, billed.PatientAmount, billed.PayerAmount));
        Assert.Empty(await Desk.BilledAsync(((IClock)clock).Today.AddDays(1), ((IClock)clock).Today.AddDays(2), Ct));
    }

    private static ReportArgs Args(params (string Key, object Value)[] values) => new(values.ToDictionary(v => v.Key, v => (object?)v.Value));

    private sealed class Store : IHospitalRepository, IHospitalUnitOfWork
    {
        private readonly List<Entity> rows = [];

        public Task<List<T>> ListAsync<T>(Expression<Func<T, bool>>? where, CancellationToken cancellationToken)
            where T : Entity
        {
            var test = where?.Compile() ?? (_ => true);
            return Task.FromResult(rows.OfType<T>().Where(test).ToList());
        }

        public Task<List<T>> NewestAsync<T>(Expression<Func<T, bool>>? where, int take, CancellationToken cancellationToken)
            where T : AuditableEntity => Task.FromResult(rows.OfType<T>().Where(where?.Compile() ?? (_ => true)).Reverse().Take(take).ToList());

        public void Add<T>(T entity)
            where T : Entity => rows.Add(entity);

        public void Remove<T>(T entity)
            where T : Entity => rows.Remove(entity);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private sealed class Ledger : IReceivablesService, ICustomerDirectory
    {
        public List<string> Customers { get; } = [];

        public List<CreateArInvoiceCommand> Invoices { get; } = [];

        public Task<Result> EnsureCustomerAsync(EnsureCustomerCommand command, CancellationToken cancellationToken)
        {
            if (!Customers.Contains(command.Code))
            {
                Customers.Add(command.Code);
            }

            return Task.FromResult(Result.Success());
        }

        public Task<Result<ArInvoiceCreated>> CreateInvoiceAsync(CreateArInvoiceCommand command, CancellationToken cancellationToken)
        {
            Invoices.Add(command);
            return Task.FromResult(Result<ArInvoiceCreated>.Success(new(Guid.NewGuid(), $"INV-{Invoices.Count:000}", command.Lines.Sum(l => l.Quantity * l.UnitPrice), false)));
        }

        public Task<CustomerInfo?> GetCustomerAsync(string customerCode, CancellationToken cancellationToken) => Task.FromResult<CustomerInfo?>(null);

        public Task<CustomerCredit?> GetCreditAsync(string customerCode, CancellationToken cancellationToken) => Task.FromResult<CustomerCredit?>(null);

        public Task<ExistingArInvoice?> FindInvoiceAsync(string customerCode, string reference, CancellationToken cancellationToken) => Task.FromResult(Existing.GetValueOrDefault(reference));

        /// <summary>What finance did, by reference.</summary>
        public Dictionary<string, ExistingArInvoice> Existing { get; } = [];
    }

    private sealed class Stock : IStockIssuing
    {
        public string? Refuse { get; set; }

        public List<IssueStockCommand> Issued { get; } = [];

        public Task<Result<StockReceived>> IssueAsync(IssueStockCommand command, CancellationToken cancellationToken)
        {
            Issued.Add(command);
            return Task.FromResult(Result<StockReceived>.Success(new(Guid.NewGuid(), $"ISS-{Issued.Count:000}", Refuse is null, Refuse)));
        }
    }

    private sealed class Lists : IUserDirectory, IOrganisation, IAccountList, IStockOnHand
    {
        Task<IReadOnlyList<UserNameInfo>> IUserDirectory.ListActiveAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<UserNameInfo>>([new("drmwangi", "Dr Mwangi")]);

        Task<IReadOnlyList<LedgerAccountInfo>> IAccountList.ListActiveAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<LedgerAccountInfo>>([]);

        public Task<OrgUnitInfo?> FindAsync(string code, CancellationToken cancellationToken) => Task.FromResult<OrgUnitInfo?>(null);

        public Task<IReadOnlyList<OrgUnitInfo>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<OrgUnitInfo>>([]);

        public Task<IReadOnlyList<string>> WithDescendantsAsync(string code, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>([code]);

        public Task<IReadOnlyList<StockOnHandInfo>> ListAsync(string warehouseCode, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StockOnHandInfo>>([new("PCM500", "Paracetamol", "tab", 100)]);
    }

    private sealed class User : ICurrentUser
    {
        public string Name { get; set; } = string.Empty;

        public string? UserName => Name;

        /// <summary>Null: everything.</summary>
        public HashSet<string>? Permissions { get; set; }

        public bool HasPermission(string permission) => Permissions?.Contains(permission) ?? true;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2027, 3, 10, 8, 0, 0, TimeSpan.Zero);

        public DateTimeOffset UtcNow => Now;
    }
}
