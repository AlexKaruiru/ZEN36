using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Host;
using Zen36.Modules.Identity.Application.Services;

namespace Zen36.IntegrationTests;

/// <summary>
/// The Development demo users (`Zen36.Host seed-demo`): every level signs in with the shared password without a forced
/// change, each sees its own modules and gets 403 elsewhere, and seeding again adds nothing.
/// </summary>
[Trait("Category", "Integration")]
public sealed class DemoUsersApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> SignIn(string user)
    {
        var response = await fixture.Factory.CreateClient().PostAsJsonAsync("/api/v1/iam/auth/login", new { userName = user, password = "123456" }, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{user}: {(int)response.StatusCode} {text}");
        var body = JsonDocument.Parse(text).RootElement;
        Assert.False(body.GetProperty("mustChangePassword").GetBoolean());
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    [Fact]
    public async Task Each_demo_level_signs_in_and_sees_only_its_own_work()
    {
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DemoUserSeeder>();
            var first = await seeder.SeedAsync("123456", Ct);
            Assert.True(first.IsSuccess, first.IsFailure ? first.Error.Message : null);
            Assert.Equal(DemoUserSeeder.Levels.Count, first.Value.Count);
            Assert.Empty((await seeder.SeedAsync("123456", Ct)).Value); // already there
        }

        var checks = new (string User, string Allowed, string Refused)[]
        {
            ("admin", "/api/v1/iam/users", "/api/v1/no-such-thing"),
            ("accountant", "/api/v1/ledger/accounts", "/api/v1/hr/employees"),
            ("approver", "/api/v1/ledger/ar/invoices", "/api/v1/no-such-thing"), // sees everything, makes nothing
            ("accountant", "/api/v1/fa/accounts", "/api/v1/hr/employees"),
            ("hrofficer", "/api/v1/hr/employees", "/api/v1/ledger/accounts"),
            ("hrofficer", "/api/v1/hr/accounts", "/api/v1/ledger/accounts"),
            ("manager", "/api/v1/prj/choices", "/api/v1/ledger/accounts"),
            ("member", "/api/v1/prj/time/projects", "/api/v1/prj/projects"),
            ("accountant", "/api/v1/prj/billing", "/api/v1/prj/projects"),
            ("approver", "/api/v1/prj/time?from=2026-12-01&to=2026-12-31", "/api/v1/prj/time/projects"),
            ("salesmanager", "/api/v1/crm/choices", "/api/v1/ledger/accounts"),
            ("sales", "/api/v1/crm/accounts", "/api/v1/sales/invoices"),
            ("legal", "/api/v1/legal/choices", "/api/v1/ledger/accounts"),
            ("legal", "/api/v1/edms/folders", "/api/v1/ledger/ap/bills"),
            ("banking", "/api/v1/bnk/choices", "/api/v1/hr/employees"),
            ("approver", "/api/v1/bnk/access/requests", "/api/v1/no-such-thing"),
            ("buyer", "/api/v1/proc/choices", "/api/v1/ledger/ap/suppliers"), // names to choose from, not the ledger or the stock
            ("buyer", "/api/v1/proc/purchase-orders", "/api/v1/inv/items"),
            ("store", "/api/v1/inv/items", "/api/v1/hr/employees"),
            ("store", "/api/v1/inv/accounts", "/api/v1/ledger/accounts"), // names to choose from, not the ledger
            ("cashier", "/api/v1/pos/tills", "/api/v1/ledger/accounts"),
            ("teacher", "/api/v1/edu/students", "/api/v1/hr/employees"),
            ("school", "/api/v1/edu/choices", "/api/v1/hr/employees"),
            ("doctor", "/api/v1/hms/patients?q=a", "/api/v1/ledger/accounts"),
            ("reception", "/api/v1/hms/choices", "/api/v1/hms/orders/worklist?department=Laboratory"),
            ("nurse", "/api/v1/hms/wards/patients", "/api/v1/hms/visits/billed?from=2026-01-01&to=2026-01-02"),
            ("labtech", "/api/v1/hms/orders/worklist?department=Laboratory", "/api/v1/hms/wards/patients"),
            ("pharmacist", "/api/v1/hms/orders/worklist?department=Pharmacy", "/api/v1/hms/wards/patients"),
            ("viewer", "/api/v1/ledger/accounts", "/api/v1/iam/security-events"),
        };
        foreach (var (user, allowed, refused) in checks)
        {
            var client = await SignIn(user);
            var ok = await client.GetAsync(allowed, Ct);
            Assert.True(ok.StatusCode == HttpStatusCode.OK, $"{user} {allowed}: {(int)ok.StatusCode} {await ok.Content.ReadAsStringAsync(Ct)}");
            var no = (await client.GetAsync(refused, Ct)).StatusCode;
            Assert.True(no is HttpStatusCode.Forbidden or HttpStatusCode.NotFound, $"{user} {refused}: {(int)no}");
        }

        // ---- Demo business data through the API as those users; a second run adds nothing.
        var log = new List<string>();
        var data = new DemoDataSeeder(DemoDataSeeder.DevClients(fixture.Factory.CreateClient), log.Add);
        Assert.True(await data.SeedAsync(Ct));
        Assert.False(await data.SeedAsync(Ct));
        var accountant = await SignIn("accountant");
        var tb = JsonDocument.Parse(await (await accountant.GetAsync("/api/v1/ledger/reports/trial-balance?to=2026-12-31", Ct)).Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(2_037_750m, tb.GetProperty("rows").EnumerateArray().Single(r => r.GetProperty("accountCode").GetString() == "3000").GetProperty("credit").GetDecimal()); // capital and opening stock
        Assert.Equal(tb.GetProperty("totalDebit").GetDecimal(), tb.GetProperty("totalCredit").GetDecimal());
        var invoices = JsonDocument.Parse(await (await accountant.GetAsync("/api/v1/ledger/ar/invoices", Ct)).Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(2, invoices.GetArrayLength()); // one approved, one waiting for the approver
        var assets = JsonDocument.Parse(await (await accountant.GetAsync("/api/v1/fa/assets", Ct)).Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(["Approved", "Pending"], assets.EnumerateArray().Select(x => x.GetProperty("status").GetString()));
        Assert.Equal(HttpStatusCode.OK, (await (await SignIn("teacher")).GetAsync("/api/v1/edu/students", Ct)).StatusCode);
        var opener = await (await SignIn("teacher")).GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/edu/exams/OPEN-T3", Ct);
        Assert.Equal((6, 6), (opener.GetProperty("sheets").GetArrayLength(), opener.GetProperty("sheets").EnumerateArray().Count(x => x.GetProperty("entered").GetInt32() == 3)));
        Assert.Equal(HttpStatusCode.OK, (await (await SignIn("doctor")).GetAsync("/api/v1/hms/patients?q=Grace", Ct)).StatusCode);
        Assert.Equal("FBC", (await (await SignIn("labtech")).GetFromJsonAsync<System.Text.Json.JsonElement>("/api/v1/hms/orders/worklist?department=Laboratory", Ct))[0].GetProperty("serviceCode").GetString());

        var billing = JsonDocument.Parse(await (await accountant.GetAsync("/api/v1/prj/billing", Ct)).Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal([300_000m, 77_250m], billing.EnumerateArray().Select(b => b.GetProperty("unbilled").GetDecimal())); // a milestone; 14.5 h + 2 h + hosting

        // A salesperson sees their own opportunities, and what hangs on them; the manager sees all.
        async Task<List<string?>> Titles(string user, string path, string name) =>
            [.. JsonDocument.Parse(await (await (await SignIn(user)).GetAsync("/api/v1/crm/" + path, Ct)).Content.ReadAsStringAsync(Ct)).RootElement.EnumerateArray().Select(x => x.GetProperty(name).GetString())];
        Assert.Equal(["Pharmacy stock control", "Staff training", "Booking and point of sale"], await Titles("salesmanager", "opportunities", "title"));
        Assert.Equal(["Staff training", "Booking and point of sale"], await Titles("sales", "opportunities", "title"));
        Assert.Equal(["Prospecting", "Proposal"], await Titles("sales", "opportunities/pipeline", "stage"));
        Assert.Equal(["Joyce Muthoni", "Booking and point of sale", "Baraka Clinics"], await Titles("sales", "activities", "about"));

        // The lease's notice day is passed or near, a hearing is coming and one return is late; the reminders have them all.
        var reminders = JsonDocument.Parse(await (await (await SignIn("legal")).GetAsync("/api/v1/legal/reminders?days=30", Ct)).Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(["Annual company return", "Business permit", "Office lease, Riverside Plaza", "Unpaid delivery claim"], reminders.EnumerateArray().Select(r => r.GetProperty("title").GetString()).Order());

        // One change is live in core banking, the others wait; a day is posted, the next lacks a ledger account.
        var bank = await SignIn("banking");
        async Task<List<JsonElement>> Rows(string path) => [.. JsonDocument.Parse(await (await bank.GetAsync("/api/v1/bnk/" + path, Ct)).Content.ReadAsStringAsync(Ct)).RootElement.EnumerateArray()];
        Assert.Equal(["E001", "E003"], (await Rows("access/users")).Select(u => u.GetProperty("staffCode").GetString()));
        Assert.Equal(["E002", "E003"], (await Rows("access/requests?status=PendingApproval")).Select(r => r.GetProperty("staffCode").GetString()).Order());
        Assert.Equal([("Imported", 1), ("Posted", 0)], (await Rows("gl?from=2026-12-01&to=2026-12-31")).Select(d => (d.GetProperty("status").GetString(), d.GetProperty("unmapped").GetInt32())));

        var approver = await SignIn("approver");
        Assert.Equal(HttpStatusCode.Forbidden, (await approver.PostAsJsonAsync("/api/v1/ledger/accounts", new { code = "1000", name = "Cash", type = "Asset" }, Ct)).StatusCode);
        var cashier = await SignIn("cashier");
        Assert.Equal(HttpStatusCode.OK, (await cashier.GetAsync("/api/v1/pos/tills/T1/catalog", Ct)).StatusCode); // items and tax codes without Inventory or the ledger
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsJsonAsync("/api/v1/pos/shifts", new { tillCode = "T1", cashier = "someone", openingFloat = 0m }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await cashier.PostAsJsonAsync("/api/v1/pos/shifts", new { tillCode = "T1", cashier = "cashier", openingFloat = 0m }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsJsonAsync("/api/v1/pos/tills", new { code = "T9", name = "Till", warehouseCode = "W1" }, Ct)).StatusCode);
    }
}
