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
/// Reporting through the API on PostgreSQL: the catalogue of every switched-on module's reports, a trial balance run on
/// real postings, a CSV export kept as a run with its file, required parameters, a schedule, and the SQL guards.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ReportingApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly HttpStatusCode[] Saved = [HttpStatusCode.OK, HttpStatusCode.Created];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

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

    [Fact]
    public async Task Trial_balance_runs_exports_and_is_scheduled()
    {
        var m = As("accountant");
        var ids = new Dictionary<string, Guid>();
        foreach (var (code, type) in new[] { ("1010", "Asset"), ("4000", "Income") })
        {
            ids[code] = (await Expect(await m.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct), HttpStatusCode.Created))
                .GetProperty("id").GetGuid();
        }

        await Expect(await m.PostAsJsonAsync("/api/v1/ledger/journals", new
        {
            entryDate = "2026-12-10", description = "Cash sale",
            lines = new object[] { new { accountId = ids["1010"], debit = 7_500m, credit = 0m }, new { accountId = ids["4000"], debit = 0m, credit = 7_500m } },
        }, Ct), Saved);

        var catalogue = await Expect(await m.GetAsync("/api/v1/rpt/reports", Ct), HttpStatusCode.OK);
        var codes = catalogue.EnumerateArray().Select(r => r.GetProperty("code").GetString()).ToHashSet();
        foreach (var expected in new[] { "fin.trial_balance", "fin.profit_and_loss", "fin.balance_sheet" })
        {
            Assert.Contains(expected, codes);
        }

        Assert.True(codes.Count >= 10, $"only {codes.Count} reports listed"); // every switched-on module adds its own

        var tb = await Expect(await m.PostAsJsonAsync("/api/v1/rpt/reports/fin.trial_balance/run", new { parameters = new Dictionary<string, string?> { ["to"] = "2026-12-31" } }, Ct),
            HttpStatusCode.OK);
        var rows = tb.GetProperty("rows").EnumerateArray().ToList();
        Assert.Contains(rows, r => r[0].GetString() == "1010" && r[3].GetDecimal() == 7_500m);
        Assert.Contains(rows, r => r[0].GetString() == "4000" && r[4].GetDecimal() == 7_500m);

        Assert.False((await m.PostAsJsonAsync("/api/v1/rpt/reports/fin.profit_and_loss/run", new { parameters = new Dictionary<string, string?>() }, Ct)).IsSuccessStatusCode); // from/to required
        Assert.Equal(HttpStatusCode.NotFound, (await m.PostAsJsonAsync("/api/v1/rpt/reports/no.such/run", new { parameters = (object?)null }, Ct)).StatusCode);

        var export = await Expect(await m.PostAsJsonAsync("/api/v1/rpt/reports/fin.trial_balance/export", new
        {
            format = "csv", parameters = new Dictionary<string, string?> { ["to"] = "2026-12-31" },
        }, Ct), Saved);
        var runId = export.GetProperty("id").GetGuid();
        Assert.Equal("Succeeded", export.GetProperty("status").GetString());
        var csv = await (await m.GetAsync($"/api/v1/rpt/runs/{runId}/file", Ct)).Content.ReadAsStringAsync(Ct);
        Assert.Contains("1010", csv, StringComparison.Ordinal);
        Assert.Contains("7500", csv.Replace(",", string.Empty, StringComparison.Ordinal).Replace(".00", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);

        var schedule = await Expect(await m.PostAsJsonAsync("/api/v1/rpt/schedules", new
        {
            name = "Monthly TB", reportCode = "fin.trial_balance", format = "csv", parameters = new Dictionary<string, string?>(), frequency = "Monthly",
            timeOfDayUtc = "05:00:00", dayOfWeek = (string?)null, dayOfMonth = (int?)1,
        }, Ct), Saved);
        var moved = await Expect(await m.PutAsJsonAsync($"/api/v1/rpt/schedules/{schedule.GetProperty("id").GetGuid()}", new
        {
            name = "Weekly TB", parameters = new Dictionary<string, string?> { ["to"] = "@today" }, frequency = "Weekly", timeOfDayUtc = "04:00:00", dayOfWeek = "Monday",
        }, Ct), HttpStatusCode.OK);
        Assert.Equal(("Weekly TB", "Monday"), (moved.GetProperty("name").GetString(), moved.GetProperty("dayOfWeek").GetString()));
        var paused = await Expect(await m.PostAsJsonAsync($"/api/v1/rpt/schedules/{schedule.GetProperty("id").GetGuid()}/active", new { isActive = false }, Ct), HttpStatusCode.OK);
        Assert.False(paused.GetProperty("isActive").GetBoolean());

        Assert.True(await SqlRefused("UPDATE rpt.report_files SET content = 'x'::bytea"));
        Assert.True(await SqlRefused("DELETE FROM rpt.report_runs"));
    }
}
