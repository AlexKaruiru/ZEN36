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
/// Projects and the banking pack through the API on PostgreSQL. Projects: time and materials with approved timesheets
/// and marked-up costs billed into AR, a fixed-price milestone invoiced, budget vs actual. Banking: HR staff synced into
/// core-banking access requests (joiner, leaver, unmapped job skipped), maker-checker, simulated gateway processing,
/// branch and role maps, and the core GL day imported and posted to the ledger. SQL guards for both.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ProjectsBankingApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly HttpStatusCode[] Saved = [HttpStatusCode.OK, HttpStatusCode.Created];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Maker => As("maker");

    private HttpClient Checker => As("checker");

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

    private async Task<List<(string Account, decimal Debit, decimal Credit)>> JournalByNumber(long number)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        await using var conn = new NpgsqlConnection(scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString());
        await conn.OpenAsync(Ct);
        await using var cmd = new NpgsqlCommand(
            """
            SELECT l.account_code, SUM(l.debit), SUM(l.credit) FROM ledger.journal_lines l JOIN ledger.journal_entries j ON j.id = l.journal_entry_id
             WHERE j.number = @n GROUP BY l.account_code ORDER BY l.account_code
            """, conn);
        cmd.Parameters.AddWithValue("n", number);
        var rows = new List<(string, decimal, decimal)>();
        await using var reader = await cmd.ExecuteReaderAsync(Ct);
        while (await reader.ReadAsync(Ct))
        {
            rows.Add((reader.GetString(0), reader.GetDecimal(1), reader.GetDecimal(2)));
        }

        return rows;
    }

    private async Task LedgerBasics(params (string Code, string Type)[] accounts)
    {
        foreach (var (code, type) in accounts)
        {
            await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created);
        }

        await Expect(await Maker.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }, Ct),
            HttpStatusCode.Created, HttpStatusCode.Conflict); // the other test in this class may have made it
    }

    [Fact]
    public async Task Project_time_and_costs_are_billed_and_a_milestone_invoiced()
    {
        await LedgerBasics(("1100", "Asset"), ("4700", "Income"));
        var m = Maker;
        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/ar/customers", new
        {
            code = "C1", name = "Ministry of Works", currencyCode = "KES", receivableAccountCode = "1100", paymentTermsDays = 30, creditLimit = (decimal?)null, taxNumber = (string?)null,
        }, Ct), HttpStatusCode.Created);

        await Expect(await m.PostAsJsonAsync("/api/v1/prj/projects", new
        {
            code = "PRJ1", name = "Road survey", manager = "maker", billing = "TimeAndMaterials", startDate = "2026-12-01", endDate = (string?)"2027-03-31",
            customerCode = (string?)"C1", contractValue = 0m, incomeAccountCode = (string?)"4700", taxCode = (string?)null, branch = (string?)null,
        }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/prj/projects/PRJ1/tasks", new { code = "SURVEY", name = "Field survey", budgetHours = 40m, budgetCost = 50_000m }, Ct), Saved);
        await Expect(await m.PutAsJsonAsync("/api/v1/prj/projects/PRJ1/members", new { userName = "maker", costRate = 1_000m, billRate = 2_500m, role = (string?)"Surveyor" }, Ct), Saved);

        var time = await Expect(await m.PostAsJsonAsync("/api/v1/prj/time", new
        {
            projectCode = "PRJ1", taskCode = "SURVEY", date = "2026-12-15", hours = 8m, description = "Site walk", billable = true, person = (string?)null,
        }, Ct), Saved);
        var timeId = time.GetProperty("id").GetGuid();
        Assert.False((await As("outsider").PostAsJsonAsync("/api/v1/prj/time", new
        {
            projectCode = "PRJ1", taskCode = "SURVEY", date = "2026-12-15", hours = 2m, description = "Not on the team", billable = true, person = (string?)null,
        }, Ct)).IsSuccessStatusCode);
        await Expect(await m.PostAsync($"/api/v1/prj/time/{timeId}/submit", null, Ct), Saved);
        Assert.Contains((await Expect(await Checker.GetAsync("/api/v1/iam/approvals", Ct), HttpStatusCode.OK)).EnumerateArray(), w => w.GetProperty("recordType").GetString() == "prj.time");
        Assert.DoesNotContain((await Expect(await m.GetAsync("/api/v1/iam/approvals", Ct), HttpStatusCode.OK)).EnumerateArray(), w => w.GetProperty("recordType").GetString() == "prj.time");
        Assert.False((await m.PostAsync($"/api/v1/prj/time/{timeId}/approve", null, Ct)).IsSuccessStatusCode); // not your own
        await Expect(await Checker.PostAsync($"/api/v1/prj/time/{timeId}/approve", null, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/prj/projects/PRJ1/costs", new
        {
            taskCode = "SURVEY", date = "2026-12-16", type = "Material", description = "Survey pegs", amount = 10_000m, billable = true, markupPercent = 10m,
        }, Ct), Saved);

        var project = await Expect(await m.GetAsync("/api/v1/prj/projects/PRJ1", Ct), HttpStatusCode.OK);
        Assert.Equal((8m, 18_000m, 31_000m), (project.GetProperty("hours").GetDecimal(), project.GetProperty("cost").GetDecimal(), project.GetProperty("unbilled").GetDecimal()));

        var choices = await Expect(await m.GetAsync("/api/v1/prj/choices", Ct), HttpStatusCode.OK);
        Assert.Contains(choices.GetProperty("incomeAccounts").EnumerateArray(), a => a.GetProperty("code").GetString() == "4700");
        Assert.DoesNotContain(choices.GetProperty("incomeAccounts").EnumerateArray(), a => a.GetProperty("code").GetString() == "1100");
        Assert.Contains(choices.GetProperty("customers").EnumerateArray(), c => c.GetProperty("name").GetString() == "Ministry of Works");
        var preview = await Expect(await m.GetAsync("/api/v1/prj/billing/PRJ1?upTo=2026-12-20", Ct), HttpStatusCode.OK);
        Assert.Equal((31_000m, 2), (preview.GetProperty("total").GetDecimal(), preview.GetProperty("lines").GetArrayLength()));
        Assert.Equal("PRJ1", Assert.Single((await Expect(await m.GetAsync("/api/v1/prj/time/projects", Ct), HttpStatusCode.OK)).EnumerateArray()).GetProperty("code").GetString());

        var billed = await Expect(await m.PostAsJsonAsync("/api/v1/prj/projects/PRJ1/bill", new { upTo = (string?)"2026-12-20" }, Ct), Saved);
        Assert.Equal(31_000m, billed.GetProperty("amount").GetDecimal()); // 8h x 2,500 + 10,000 + 10%
        var arInvoice = await Expect(await m.GetAsync($"/api/v1/ledger/ar/invoices?customer=C1", Ct), HttpStatusCode.OK);
        Assert.Contains(arInvoice.EnumerateArray(), i => i.GetProperty("grossTotal").GetDecimal() == 31_000m);
        Assert.False((await m.PostAsJsonAsync("/api/v1/prj/projects/PRJ1/bill", new { upTo = (string?)"2026-12-20" }, Ct)).IsSuccessStatusCode); // nothing left

        // ---- Finance rejects it: the hours and costs are billed again.
        Assert.False((await m.PostAsync("/api/v1/prj/projects/PRJ1/invoices/1/free", null, Ct)).IsSuccessStatusCode);
        Assert.True(await SqlRefused($"UPDATE prj.time_entries SET invoice_number = NULL WHERE id = '{timeId}'"));
        await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/ar/invoices/{billed.GetProperty("invoiceId").GetGuid()}/reject", new { remarks = "Wrong rate" }, Ct), HttpStatusCode.OK);
        Assert.False((await Expect(await m.PostAsync("/api/v1/prj/projects/PRJ1/invoices/1/free", null, Ct), Saved)).GetProperty("canFree").GetBoolean());
        billed = await Expect(await m.PostAsJsonAsync("/api/v1/prj/projects/PRJ1/bill", new { upTo = (string?)"2026-12-20" }, Ct), Saved);
        Assert.Equal(("PRJ-PRJ1-2", 31_000m), (billed.GetProperty("reference").GetString(), billed.GetProperty("amount").GetDecimal()));

        await Expect(await m.PostAsJsonAsync("/api/v1/prj/projects", new
        {
            code = "PRJ2", name = "Bridge design", manager = "maker", billing = "FixedPrice", startDate = "2026-12-01", endDate = (string?)null,
            customerCode = (string?)"C1", contractValue = 300_000m, incomeAccountCode = (string?)"4700", taxCode = (string?)null, branch = (string?)null,
        }, Ct), Saved);
        var withMilestone = await Expect(await m.PostAsJsonAsync("/api/v1/prj/projects/PRJ2/milestones", new { name = "Concept approved", dueDate = "2026-12-18", amount = 100_000m }, Ct), Saved);
        var milestone = withMilestone.GetProperty("milestones")[0].GetProperty("id").GetGuid();
        Assert.False((await m.PostAsync($"/api/v1/prj/projects/PRJ2/milestones/{milestone}/invoice", null, Ct)).IsSuccessStatusCode); // not reached yet
        await Expect(await m.PutAsJsonAsync($"/api/v1/prj/projects/PRJ2/milestones/{milestone}", new { name = "Concept agreed", dueDate = "2026-12-19", amount = 100_000m }, Ct), Saved);
        await Expect(await m.PostAsync($"/api/v1/prj/projects/PRJ2/milestones/{milestone}/reach", null, Ct), Saved);
        await Expect(await m.PostAsync($"/api/v1/prj/projects/PRJ2/milestones/{milestone}/invoice", null, Ct), Saved);
        var first = (await Expect(await m.GetAsync("/api/v1/prj/projects/PRJ2/invoices", Ct), HttpStatusCode.OK))[0].GetProperty("invoiceId").GetGuid();
        await Expect(await Checker.PostAsJsonAsync($"/api/v1/ledger/ar/invoices/{first}/reject", new { remarks = "Too early" }, Ct), HttpStatusCode.OK);
        await Expect(await m.PostAsync("/api/v1/prj/projects/PRJ2/invoices/1/free", null, Ct), Saved);
        await Expect(await m.PostAsync($"/api/v1/prj/projects/PRJ2/milestones/{milestone}/invoice", null, Ct), Saved);
        Assert.Equal(100_000m, (await Expect(await m.GetAsync("/api/v1/prj/projects/PRJ2", Ct), HttpStatusCode.OK)).GetProperty("billed").GetDecimal());

        var invoices = await Expect(await m.GetAsync("/api/v1/prj/billing", Ct), HttpStatusCode.OK);
        Assert.Equal([31_000m, 100_000m], invoices.EnumerateArray().Select(b => b.GetProperty("billed").GetDecimal()));
        Assert.NotEqual(JsonValueKind.Null, (await Expect(await m.GetAsync("/api/v1/prj/projects/PRJ2/invoices", Ct), HttpStatusCode.OK))[0].GetProperty("invoiceId").ValueKind);

        Assert.True(await SqlRefused($"UPDATE prj.time_entries SET hours = 1 WHERE id = '{timeId}'"));
        Assert.True(await SqlRefused($"DELETE FROM prj.time_entries WHERE id = '{timeId}'"));
        Assert.True(await SqlRefused("UPDATE prj.costs SET amount = 1"));
        Assert.True(await SqlRefused("UPDATE prj.milestones SET amount = 1"));
        Assert.True(await SqlRefused("DELETE FROM prj.invoices"));
        Assert.True(await SqlRefused("UPDATE prj.projects SET code = 'PRJ9' WHERE code = 'PRJ1'"));
    }

    private async Task Employee(string code, string name, string? department, string? jobTitle, string hired, string? left) =>
        await Expect(await Maker.PostAsJsonAsync("/api/v1/hr/employees", new
        {
            code, name, department, jobTitle, hireDate = hired, exitDate = left, basicSalary = 50_000m,
        }, Ct), HttpStatusCode.Created);

    [Fact]
    public async Task Staff_changes_flow_to_core_banking_and_the_core_gl_posts()
    {
        await LedgerBasics(("1010", "Asset"), ("4000", "Income"));
        var m = Maker;
        // Branches are off in the default set-up (Iam:Branches), so staff go to the default core branch.
        await Expect(await m.PutAsJsonAsync("/api/v1/bnk/maps/roles", new { jobTitle = "Teller", roles = new[] { "TELLER", "ENQUIRY" }, department = (string?)null }, Ct), Saved);

        await Employee("E1", "New Teller", "Operations", "Teller", "2026-12-01", null);
        await Employee("E2", "Leaving Teller", null, "Teller", "2024-01-01", "2026-12-15");
        await Employee("E3", "Gardener", null, "Gardener", "2025-01-01", null);
        await Expect(await m.PostAsJsonAsync("/api/v1/bnk/access/users", new
        {
            staffCode = "E2", name = "Leaving Teller", coreUserId = "U200", coreBranchCode = "001", roles = new[] { "TELLER", "ENQUIRY" },
        }, Ct), Saved);

        var sync = await Expect(await m.PostAsync("/api/v1/bnk/access/sync", null, Ct), Saved);
        var raised = sync.GetProperty("raised").EnumerateArray().ToList();
        Assert.Contains(raised, r => r.GetProperty("staffCode").GetString() == "E1" && r.GetProperty("kind").GetString() == "Create"
            && r.GetProperty("coreBranchCode").GetString() == "001");
        Assert.Contains(raised, r => r.GetProperty("staffCode").GetString() == "E2" && r.GetProperty("kind").GetString() == "Disable");
        Assert.Contains(sync.GetProperty("skipped").EnumerateArray(), s => s.GetProperty("staffCode").GetString() == "E3"); // no roles for a gardener
        Assert.Empty((await Expect(await m.PostAsync("/api/v1/bnk/access/sync", null, Ct), Saved)).GetProperty("raised").EnumerateArray()); // nothing new

        Assert.Equal("Approved", raised.Single(r => r.GetProperty("kind").GetString() == "Disable").GetProperty("status").GetString()); // leavers are cut off at once
        foreach (var number in raised.Where(r => r.GetProperty("status").GetString() == "PendingApproval").Select(r => r.GetProperty("number").GetString()))
        {
            Assert.Contains((await Expect(await Checker.GetAsync("/api/v1/iam/approvals", Ct), HttpStatusCode.OK)).EnumerateArray(), w => w.GetProperty("number").GetString() == number);
            Assert.DoesNotContain((await Expect(await m.GetAsync("/api/v1/iam/approvals", Ct), HttpStatusCode.OK)).EnumerateArray(), w => w.GetProperty("number").GetString() == number);
            Assert.False((await m.PostAsync($"/api/v1/bnk/access/requests/{number}/approve", null, Ct)).IsSuccessStatusCode); // raised by maker
            await Expect(await Checker.PostAsync($"/api/v1/bnk/access/requests/{number}/approve", null, Ct), Saved);
        }

        var processed = await Expect(await m.PostAsync("/api/v1/bnk/access/process", null, Ct), Saved);
        Assert.Equal((2, 0), (processed.GetProperty("done").GetInt32(), processed.GetProperty("failed").GetInt32()));
        var users = (await Expect(await m.GetAsync("/api/v1/bnk/access/users", Ct), HttpStatusCode.OK)).EnumerateArray().ToList();
        Assert.Equal("Active", users.Single(u => u.GetProperty("staffCode").GetString() == "E1").GetProperty("status").GetString());
        Assert.Equal("Disabled", users.Single(u => u.GetProperty("staffCode").GetString() == "E2").GetProperty("status").GetString());

        // ---- The core banking GL day lands in the ledger through the account map.
        await Expect(await m.PutAsJsonAsync("/api/v1/bnk/maps/gl", new { coreAccount = "10001", accountCode = "1010" }, Ct), Saved);
        await Expect(await m.PutAsJsonAsync("/api/v1/bnk/maps/gl", new { coreAccount = "40001", accountCode = "4000" }, Ct), Saved);
        await Expect(await m.PostAsJsonAsync("/api/v1/bnk/gl", new
        {
            businessDate = "2026-12-21", lines = new[]
            {
                new { coreAccount = "10001", debit = 5_000m, credit = 0m, name = (string?)"Cash" }, new { coreAccount = "40001", debit = 0m, credit = 5_000m, name = (string?)"Fees" },
            },
        }, Ct), Saved);
        // Totals for the wrong day can go until they are posted; a map can go too.
        var wrong = new { businessDate = "2026-12-22", lines = new[] { new { coreAccount = "10001", debit = 5m, credit = 0m }, new { coreAccount = "40001", debit = 0m, credit = 5m } } };
        await Expect(await m.PostAsJsonAsync("/api/v1/bnk/gl", wrong, Ct), Saved);
        Assert.Equal(HttpStatusCode.NoContent, (await m.DeleteAsync("/api/v1/bnk/gl/2026-12-22", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await m.GetAsync("/api/v1/bnk/gl/2026-12-22", Ct)).StatusCode);
        Assert.False((await m.PutAsJsonAsync("/api/v1/bnk/maps/gl", new { coreAccount = "40002", accountCode = "NONE" }, Ct)).IsSuccessStatusCode);
        var extra = await Expect(await m.PutAsJsonAsync("/api/v1/bnk/maps/gl", new { coreAccount = "40002", accountCode = "4000" }, Ct), Saved);
        Assert.Equal(HttpStatusCode.NoContent, (await m.DeleteAsync($"/api/v1/bnk/maps/gl/{extra.GetProperty("id").GetGuid()}", Ct)).StatusCode);
        var posted = await Expect(await Checker.PostAsync("/api/v1/bnk/gl/2026-12-21/post", null, Ct), Saved);
        Assert.Equal("Posted", posted.GetProperty("status").GetString());
        Assert.Equal([("1010", 5_000m, 0m), ("4000", 0m, 5_000m)], await JournalByNumber(posted.GetProperty("journalNumber").GetInt64()));
        Assert.False((await m.PostAsJsonAsync("/api/v1/bnk/gl", new
        {
            businessDate = "2026-12-21", lines = new[] { new { coreAccount = "10001", debit = 1m, credit = 0m, name = (string?)null }, new { coreAccount = "40001", debit = 0m, credit = 1m, name = (string?)null } },
        }, Ct)).IsSuccessStatusCode); // that day is already posted

        Assert.True(await SqlRefused("DELETE FROM bnk.access_requests"));
        Assert.True(await SqlRefused("UPDATE bnk.access_requests SET roles = 'ADMIN'"));
        Assert.True(await SqlRefused("DELETE FROM bnk.core_users"));
        Assert.True(await SqlRefused("UPDATE bnk.gl_lines SET debit = 1"));
        Assert.True(await SqlRefused("DELETE FROM bnk.gl_lines"));
        Assert.True(await SqlRefused("DELETE FROM bnk.gl_batches"));
        Assert.False((await m.DeleteAsync("/api/v1/bnk/gl/2026-12-21", Ct)).IsSuccessStatusCode);
    }
}
