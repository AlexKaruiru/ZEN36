using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// The hospital pack through the API on PostgreSQL: payers with co-pay and payer prices, services, a ward, a patient with
/// insurance cover; an appointment; a visit with vitals, notes, a diagnosis, lab, consultation and pharmacy orders
/// (result verified by a second user, drugs dispensed from stock), admission and discharge, billing split between insurer
/// and patient into AR, claims submitted; and the SQL guards that keep clinical and billing records as written.
/// </summary>
[Trait("Category", "Integration")]
public sealed class HealthcareApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly HttpStatusCode[] Saved = [HttpStatusCode.OK, HttpStatusCode.Created];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Clerk => As("clerk");

    private HttpClient As(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, params HttpStatusCode[] status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(status.Contains(response.StatusCode), $"{(int)response.StatusCode} {response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<bool> SqlRefused(string sql)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    private async Task<JsonElement> Visit(string visitNo) => await Expect(await Clerk.GetAsync($"/api/v1/hms/visits/{visitNo}", Ct), HttpStatusCode.OK);

    private static Guid OrderId(JsonElement visit, string service) =>
        visit.GetProperty("orders").EnumerateArray().Single(o => o.GetProperty("serviceCode").GetString() == service).GetProperty("id").GetGuid();

    [Fact]
    public async Task Insured_patient_visit_from_triage_to_claim()
    {
        var c = Clerk;
        foreach (var (code, type) in new[] { ("1100", "Asset"), ("1200", "Asset"), ("3000", "Equity"), ("4600", "Income"), ("4610", "Income"), ("4620", "Income"), ("4630", "Income"),
                     ("5100", "Expense"), ("5900", "Expense") })
        {
            await Expect(await c.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await c.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct), HttpStatusCode.Created);
        await Expect(await c.PostAsJsonAsync("/api/v1/inv/warehouses", new { code = "PHARM", name = "Pharmacy" }, Ct), HttpStatusCode.Created);
        await Expect(await c.PostAsJsonAsync("/api/v1/inv/items", new
        {
            code = "AMOX", name = "Amoxicillin 500mg", unit = "cap", inventoryAccountCode = "1200", adjustmentAccountCode = "5900", reorderLevel = (decimal?)null,
        }, Ct), HttpStatusCode.Created);
        var stock = await Expect(await c.PostAsJsonAsync("/api/v1/inv/stock-documents", new
        {
            kind = "Receipt", date = "2026-12-01", warehouseCode = "PHARM", toWarehouseCode = (string?)null, contraAccountCode = (string?)"3000", reference = "OPEN", notes = (string?)null,
            lines = new[] { new { itemCode = "AMOX", quantity = 100m, unitCost = (decimal?)10m } },
        }, Ct), HttpStatusCode.Created);
        await Expect(await As("store.checker").PostAsJsonAsync($"/api/v1/inv/stock-documents/{stock.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

        // ---- Set-up: payers, services, ward, patient.
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/payers", new { code = "CASH", name = "Cash patients", kind = "Cash", coPayPercent = 0m, requiresPreAuth = false }, Ct), Saved);
        var insurer = await Expect(await c.PostAsJsonAsync("/api/v1/hms/payers", new { code = "INS1", name = "Afya Insurance", kind = "Insurer", coPayPercent = 10m, requiresPreAuth = true }, Ct), Saved);
        Assert.False(string.IsNullOrEmpty(insurer.GetProperty("customerCode").GetString())); // the insurer is an AR customer
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/services", new { code = "CONS", name = "Consultation", department = "Consultation", incomeAccountCode = "4600", price = 1_000m, itemCode = (string?)null }, Ct), Saved);
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/services", new { code = "FBC", name = "Full blood count", department = "Laboratory", incomeAccountCode = "4610", price = 800m, itemCode = (string?)null }, Ct), Saved);
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/services", new { code = "AMOX", name = "Amoxicillin", department = "Pharmacy", incomeAccountCode = "4620", price = 50m, itemCode = (string?)"AMOX" }, Ct), Saved);
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/services", new { code = "BED", name = "General ward bed", department = "Ward", incomeAccountCode = "4630", price = 3_000m, itemCode = (string?)null }, Ct), Saved);
        var moved = await c.PutAsJsonAsync("/api/v1/hms/services/FBC", new { name = "Full blood count", price = 800m, isActive = true, incomeAccountCode = "4600" }, Ct);
        Assert.Equal("4600", (await moved.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct)).GetProperty("incomeAccountCode").GetString());
        moved = await c.PutAsJsonAsync("/api/v1/hms/services/FBC", new { name = "Full blood count", price = 800m, isActive = true, incomeAccountCode = "4610" }, Ct);
        await Expect(moved, Saved);
        moved = await c.PutAsJsonAsync("/api/v1/hms/services/FBC", new { name = "Full blood count", price = 800m, isActive = true }, Ct);
        Assert.Equal("4610", (await moved.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(Ct)).GetProperty("incomeAccountCode").GetString());
        await Expect(await c.PutAsJsonAsync("/api/v1/hms/services/CONS/payer-price", new { payerCode = "INS1", price = (decimal?)1_200m, excluded = false }, Ct), Saved);
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/wards", new { code = "W1", name = "General ward", gender = (string?)null, bedCount = 1, bedServiceCode = "BED", branch = (string?)null }, Ct), Saved);

        await Expect(await c.PostAsJsonAsync("/api/v1/hms/patients", new
        {
            patientNo = "P001", firstName = "Grace", lastName = "Atieno", gender = "F", dateOfBirth = (string?)"1990-05-01", nationalId = (string?)"12345678",
            phone = (string?)"+254711000000", nextOfKinName = (string?)"Tom", nextOfKinPhone = (string?)"+254722000000",
        }, Ct), Saved);
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/patients", new
        {
            patientNo = "P002", firstName = "Peter", lastName = "Ouma", gender = "M", dateOfBirth = (string?)null, nationalId = (string?)null,
            phone = (string?)null, nextOfKinName = (string?)null, nextOfKinPhone = (string?)null,
        }, Ct), Saved);
        await Expect(await c.PutAsJsonAsync("/api/v1/hms/patients/P001/cover", new { payerCode = "INS1", memberNo = "AFYA-7788", validTo = (string?)"2027-12-31" }, Ct), Saved);

        var appointment = await Expect(await c.PostAsJsonAsync("/api/v1/hms/appointments", new
        {
            patientNo = "P001", clinician = "dr.mwangi", startsAt = DateTimeOffset.UtcNow.AddDays(1).ToString("O"), minutes = 20, reason = (string?)"Fever", branch = (string?)null,
        }, Ct), Saved);
        await Expect(await c.PostAsync($"/api/v1/hms/appointments/{appointment.GetProperty("id").GetGuid()}/cancel", null, Ct), HttpStatusCode.OK);

        // What the screens need: choices, corrections, a number by itself, search in the database.
        var choices = await Expect(await c.GetAsync("/api/v1/hms/choices", Ct), HttpStatusCode.OK);
        Assert.True(choices.GetProperty("billingReady").GetBoolean() && choices.GetProperty("pharmacyReady").GetBoolean(), choices.GetRawText());
        Assert.Equal(100m, choices.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString() == "AMOX").GetProperty("quantity").GetDecimal());
        Assert.Equal(4, choices.GetProperty("incomeAccounts").GetArrayLength());
        Assert.Equal("Afya", (await Expect(await c.PutAsJsonAsync("/api/v1/hms/payers/INS1", new { name = "Afya", coPayPercent = 10m, requiresPreAuth = true, isActive = true }, Ct), HttpStatusCode.OK)).GetProperty("name").GetString());
        Assert.Equal(1, (await Expect(await c.PutAsJsonAsync("/api/v1/hms/wards/W1", new { name = "Ward one", bedCount = 1, bedServiceCode = "BED" }, Ct), HttpStatusCode.OK)).GetProperty("free").GetInt32());
        Assert.Equal("P0003", (await Expect(await c.PostAsJsonAsync("/api/v1/hms/patients", new { firstName = "Ruth", lastName = "Naliaka", gender = "F" }, Ct), Saved)).GetProperty("patientNo").GetString());
        await Expect(await c.PostAsJsonAsync("/api/v1/hms/patients", new { firstName = "Grace", lastName = "Atieno", gender = "F", nationalId = "12345678" }, Ct), HttpStatusCode.Conflict);
        await Expect(await c.PutAsJsonAsync("/api/v1/hms/patients/P0003", new { firstName = "Ruth", lastName = "Naliaka", gender = "F", phone = "+254733000000" }, Ct), HttpStatusCode.OK);
        Assert.Equal(1, (await Expect(await c.GetAsync("/api/v1/hms/patients?q=ruth%20nal", Ct), HttpStatusCode.OK)).GetArrayLength());
        Assert.Equal("P0003", (await Expect(await c.GetAsync("/api/v1/hms/patients", Ct), HttpStatusCode.OK))[0].GetProperty("patientNo").GetString()); // the latest first

        // ---- The visit.
        var visit = await Expect(await c.PostAsJsonAsync("/api/v1/hms/visits", new { patientNo = "P001", payerCode = (string?)"INS1", branch = (string?)null, preAuthNo = (string?)null }, Ct), Saved);
        var no = visit.GetProperty("visitNo").GetString()!;
        await Expect(await c.PostAsJsonAsync($"/api/v1/hms/visits/{no}/vitals", new { temperatureC = (decimal?)38.4m, pulse = (int?)96, systolic = (int?)118, diastolic = (int?)76 }, Ct), Saved);
        await Expect(await c.PostAsJsonAsync($"/api/v1/hms/visits/{no}/notes", new { kind = "Complaint", text = "Fever for three days" }, Ct), Saved);
        await Expect(await c.PostAsJsonAsync($"/api/v1/hms/visits/{no}/diagnoses", new { icd10Code = "J02.9", description = "Acute pharyngitis", primary = true }, Ct), Saved);
        foreach (var (service, qty) in new[] { ("CONS", 1m), ("FBC", 1m), ("AMOX", 10m) })
        {
            await Expect(await c.PostAsJsonAsync($"/api/v1/hms/visits/{no}/orders", new { serviceCode = service, quantity = qty, instructions = (string?)null }, Ct), Saved);
        }

        visit = await Visit(no);
        var lab = OrderId(visit, "FBC");
        Assert.Contains((await Expect(await c.GetAsync("/api/v1/hms/orders/worklist?department=Laboratory", Ct), HttpStatusCode.OK)).EnumerateArray(),
            o => o.GetProperty("orderId").GetGuid() == lab);
        await Expect(await As("lab.tech").PostAsJsonAsync($"/api/v1/hms/orders/{lab}/result", new { result = "WBC 13.2 (high)", abnormal = true }, Ct), Saved);
        Assert.False((await As("lab.tech").PostAsync($"/api/v1/hms/orders/{lab}/verify", null, Ct)).IsSuccessStatusCode); // the one who resulted cannot verify
        await Expect(await As("lab.lead").PostAsync($"/api/v1/hms/orders/{lab}/verify", null, Ct), Saved);
        await Expect(await As("pharmacist").PostAsync($"/api/v1/hms/orders/{OrderId(visit, "AMOX")}/dispense", null, Ct), Saved);
        await Expect(await c.PostAsync($"/api/v1/hms/orders/{OrderId(visit, "CONS")}/done", null, Ct), Saved);
        var drugs = (await Expect(await c.GetAsync("/api/v1/inv/balances?itemCode=AMOX&warehouseCode=PHARM", Ct), HttpStatusCode.OK))[0];
        Assert.Equal(90m, drugs.GetProperty("quantity").GetDecimal());

        // ---- Admit for a night; the one bed is then taken.
        await Expect(await c.PostAsJsonAsync($"/api/v1/hms/visits/{no}/admit", new { wardCode = "W1", bedNo = (string?)"1" }, Ct), Saved);
        Assert.Equal("1", (await Expect(await c.GetAsync("/api/v1/hms/wards/patients", Ct), HttpStatusCode.OK))[0].GetProperty("bedNo").GetString());
        var other = await Expect(await c.PostAsJsonAsync("/api/v1/hms/visits", new { patientNo = "P002", payerCode = (string?)null, branch = (string?)null, preAuthNo = (string?)null }, Ct), Saved);
        Assert.False((await c.PostAsJsonAsync($"/api/v1/hms/visits/{other.GetProperty("visitNo").GetString()}/admit", new { wardCode = "W1", bedNo = (string?)null }, Ct))
            .IsSuccessStatusCode);
        await Expect(await c.PostAsync($"/api/v1/hms/visits/{no}/discharge", null, Ct), Saved);

        // ---- Bill: insurer 90%, patient 10% co-pay, both into AR.
        var draft = await Expect(await c.GetAsync($"/api/v1/hms/visits/{no}/bill", Ct), HttpStatusCode.OK);
        var total = draft.GetProperty("total").GetDecimal();
        Assert.True(total >= 1_200m + 800m + 500m + 3_000m, draft.GetRawText()); // payer price for consultation, a bed day at least
        Assert.False((await c.PostAsync($"/api/v1/hms/visits/{no}/bill", null, Ct)).IsSuccessStatusCode); // this insurer needs a pre-authorisation first
        await Expect(await c.PutAsync($"/api/v1/hms/visits/{no}/pre-auth?number=PA-5521", null, Ct), Saved);
        var bill = await Expect(await c.PostAsync($"/api/v1/hms/visits/{no}/bill", null, Ct), Saved);
        Assert.Equal((total, decimal.Round(total * 0.9m, 2), decimal.Round(total * 0.1m, 2)),
            (bill.GetProperty("total").GetDecimal(), bill.GetProperty("payerTotal").GetDecimal(), bill.GetProperty("patientTotal").GetDecimal()));
        Assert.Equal(2, bill.GetProperty("invoices").GetArrayLength());
        Assert.False((await c.PostAsJsonAsync($"/api/v1/hms/visits/{no}/notes", new { kind = "Progress", text = "After billing" }, Ct)).IsSuccessStatusCode); // closed

        // ---- Finance rejects the claim: the visit opens again and only the claim is billed anew.
        Assert.False((await c.PostAsync($"/api/v1/hms/visits/{no}/reopen", null, Ct)).IsSuccessStatusCode);
        Assert.True(await SqlRefused($"UPDATE hms.visits SET closed_at = NULL WHERE visit_no = '{no}'"));
        var rejected = (await Expect(await c.GetAsync("/api/v1/ledger/ar/invoices?customer=PY-INS1", Ct), HttpStatusCode.OK))[0].GetProperty("id").GetGuid();
        await Expect(await As("checker").PostAsJsonAsync($"/api/v1/ledger/ar/invoices/{rejected}/reject", new { remarks = "Wrong member" }, Ct), HttpStatusCode.OK);
        await Expect(await c.PostAsync($"/api/v1/hms/visits/{no}/reopen", null, Ct), Saved);
        bill = await Expect(await c.PostAsync($"/api/v1/hms/visits/{no}/bill", null, Ct), Saved);
        Assert.Equal(["Waiting", "Rejected", "Waiting"], bill.GetProperty("invoices").EnumerateArray().Select(i => i.GetProperty("state").GetString()));
        Assert.True(await SqlRefused("UPDATE hms.visit_invoices SET claim_batch = 'X' WHERE rejected_on IS NOT NULL"));

        var billed = await Expect(await c.GetAsync($"/api/v1/hms/visits/billed?from={DateTime.UtcNow.AddDays(-1):yyyy-MM-dd}&to={DateTime.UtcNow:yyyy-MM-dd}", Ct), HttpStatusCode.OK);
        Assert.Equal(total, billed[0].GetProperty("total").GetDecimal());
        Assert.StartsWith("J02.9", (await Expect(await c.GetAsync("/api/v1/hms/patients/P001/visits", Ct), HttpStatusCode.OK))[0].GetProperty("diagnosis").GetString());

        var claims = await Expect(await c.GetAsync("/api/v1/hms/claims?payer=INS1&from=2026-12-01&to=2026-12-31", Ct), HttpStatusCode.OK);
        var claim = claims.EnumerateArray().Single();
        Assert.Equal(("Pending", "PA-5521", "AFYA-7788"), (claim.GetProperty("status").GetString(), claim.GetProperty("preAuthNo").GetString(), claim.GetProperty("memberNo").GetString()));
        var submitted = await Expect(await c.PostAsJsonAsync("/api/v1/hms/claims/submit", new { payerCode = "INS1", year = 2026, month = 12, batch = "AFYA-2026-12" }, Ct), Saved);
        Assert.Equal(1, submitted.GetProperty("claims").GetInt32());

        Assert.True(await SqlRefused("UPDATE hms.patients SET patient_no = 'P999' WHERE patient_no = 'P001'"));
        Assert.True(await SqlRefused("DELETE FROM hms.patients WHERE patient_no = 'P002'"));
        Assert.True(await SqlRefused($"UPDATE hms.visits SET payer_code = 'CASH' WHERE visit_no = '{no}'"));
        Assert.True(await SqlRefused("UPDATE hms.clinical_notes SET text = 'changed'"));
        Assert.True(await SqlRefused("UPDATE hms.charges SET amount = 1"));
        Assert.True(await SqlRefused("DELETE FROM hms.visit_invoices"));
    }
}
