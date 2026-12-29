using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Attendance and unpaid leave in payroll, and leaving: notice, held pay, clearance, final pay less what was not given back.</summary>
[Trait("Category", "Integration")]
public sealed class LeavingApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK, string? code = null)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode} {text}");
        var json = JsonDocument.Parse(text).RootElement.Clone();
        if (code is not null)
        {
            Assert.Equal(code, json.GetProperty("code").GetString());
        }

        return json;
    }

    [Fact]
    public async Task Pay_follows_attendance_and_waits_for_clearance()
    {
        await using var app = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("Hr:DeductAbsence", "true").UseSetting("Hr:NotReturnedAccountCode", "4900"));
        HttpClient As(string user)
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
            return client;
        }

        var (maker, checker) = (As("maker"), As("checker"));
        Task<HttpResponseMessage> Post(string path, object body, HttpClient? who = null) => (who ?? maker).PostAsJsonAsync($"/api/v1/{path}", body, Ct);
        foreach (var (code, type) in new[] { ("2300", "Liability"), ("4900", "Income"), ("6000", "Expense") })
        {
            await Expect(await Post("ledger/accounts", new { code, name = $"Account {code}", type }), HttpStatusCode.Created);
        }

        await Expect(await Post("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }), HttpStatusCode.Created);

        // November 2026 has 21 working days (Monday to Friday, no holidays entered).
        foreach (var (code, hireDate) in new[] { ("E1", "2025-01-01"), ("E2", "2026-11-16"), ("E3", "2025-01-01"), ("E4", "2025-01-01") })
        {
            await Expect(await Post("hr/employees", new { code, name = $"Person {code}", department = (string?)null, jobTitle = (string?)null, hireDate, exitDate = (string?)null, basicSalary = 21_000 }), HttpStatusCode.Created);
        }

        // Everyone was there, but for one day of E1.
        for (var day = new DateOnly(2026, 10, 1); day <= new DateOnly(2026, 11, 30); day = day.AddDays(1))
        {
            foreach (var code in new[] { "E1", "E2", "E3", "E4" }.Where(c => (c != "E2" || day >= new DateOnly(2026, 11, 16)) && !(c == "E1" && day == new DateOnly(2026, 11, 10))))
            {
                await Expect(await maker.PutAsJsonAsync($"/api/v1/hr/attendance/days/{day:yyyy-MM-dd}/employees/{code}/mark", new { mark = "Present" }, Ct));
            }
        }

        await Expect(await Post("hr/leave/types", new { code = "UL", name = "Unpaid leave", daysPerYear = (int?)null, isPaid = false, countsAllDays = false, carryOverDays = 0 }), HttpStatusCode.Created);
        var leave = await Expect(await Post("hr/leave/requests", new { employeeCode = "E1", typeCode = "UL", from = "2026-11-12", to = "2026-11-12", portion = 0.5 }), HttpStatusCode.Created);
        await Expect(await Post($"hr/leave/requests/{leave.GetProperty("id").GetGuid()}/approve", new { }, checker));

        // E3 and E4 give notice, their pay waits from November.
        await Expect(await maker.PutAsJsonAsync("/api/v1/hr/leaving/setup", new { checks = new[] { new { area = "ICT", name = "Laptop" }, new { area = "Stores", name = "Uniform" } } }, Ct));
        Task<HttpResponseMessage> Notice(string employeeCode, string lastDay) => Post("hr/leaving", new { employeeCode, reason = "Resigned", noticeOn = "2026-11-02", lastDay, holdFrom = "2026-11-01" });
        var e3 = await Expect(await Notice("E3", "2026-12-04"), HttpStatusCode.Created);
        await Expect(await Notice("E3", "2026-12-04"), HttpStatusCode.Conflict, "hr.notice_exists");
        var e4 = await Expect(await Notice("E4", "2026-12-04"), HttpStatusCode.Created);
        var (id, other) = (e3.GetProperty("id").GetGuid(), e4.GetProperty("id").GetGuid());

        var november = new { period = "2026-11-01", payDate = "2026-11-30" };
        var preview = await Expect(await maker.GetAsync("/api/v1/hr/payroll-runs/preview?period=2026-11-01&payDate=2026-11-30", Ct));
        Assert.Equal(["Person E3", "Person E4"], preview.GetProperty("held").EnumerateArray().Select(h => h.GetString()));
        var run = await Expect(await Post("hr/payroll-runs", november), HttpStatusCode.Created);
        var slips = run.GetProperty("payslips").EnumerateArray().ToList();
        Assert.Equal(["E1", "E2"], slips.Select(p => p.GetProperty("employeeCode").GetString()));
        Assert.Equal((19_500m, 21_000m, 0.5m, 1m), (slips[0].GetProperty("basic").GetDecimal(), slips[0].GetProperty("fullBasic").GetDecimal(),
            slips[0].GetProperty("unpaidLeaveDays").GetDecimal(), slips[0].GetProperty("absentDays").GetDecimal()));
        Assert.Equal((11_000m, 10m), (slips[1].GetProperty("basic").GetDecimal(), slips[1].GetProperty("notEmployedDays").GetDecimal())); // started on the 16th
        await Expect(await Post($"hr/payroll-runs/{run.GetProperty("id").GetGuid()}/approve", new { }, checker));

        // Not before everything is settled.
        await Expect(await maker.PutAsJsonAsync($"/api/v1/hr/leaving/{id}", new { lastDay = "2026-12-04" }, Ct), HttpStatusCode.Conflict, "hr.hold_fixed");
        await Expect(await Post($"hr/leaving/{id}/clear", new { }), HttpStatusCode.Conflict, "hr.leaving_not_ready");
        await Expect(await Post($"hr/leaving/{id}/final-pay", new { payDate = "2026-12-10" }), HttpStatusCode.Conflict, "hr.nothing_to_pay");
        for (var day = new DateOnly(2026, 12, 1); day <= new DateOnly(2026, 12, 4); day = day.AddDays(1))
        {
            await Expect(await maker.PutAsJsonAsync($"/api/v1/hr/attendance/days/{day:yyyy-MM-dd}/employees/E3/mark", new { mark = "Present" }, Ct));
        }

        var items = e3.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToList();
        Task<HttpResponseMessage> Decide(Guid item, object body) => maker.PutAsJsonAsync($"/api/v1/hr/leaving/{id}/items/{item}", body, Ct);
        await Expect(await Decide(items[0], new { state = "Charged" }), HttpStatusCode.BadRequest);
        await Expect(await Decide(items[0], new { state = "Charged", amount = 23_000, note = "Not returned" }));
        await Expect(await Decide(items[1], new { state = "Done" }));
        var cleared = await Expect(await Post($"hr/leaving/{id}/clear", new { }));
        Assert.Equal(["2026-11-01", "2026-12-01"], cleared.GetProperty("toPay").EnumerateArray().Select(p => p.GetString()));

        // November whole and 4 of December's 23 days: 21,000 + 3,652.17. The laptop takes two thirds of each; the rest stays owed.
        var paid = await Expect(await Post($"hr/leaving/{id}/final-pay", new { payDate = "2026-12-10" }));
        await Expect(await Post($"hr/leaving/{id}/final-pay", new { payDate = "2026-12-10" }), HttpStatusCode.Conflict, "hr.nothing_to_pay");
        var runs = paid.GetProperty("finalRuns").EnumerateArray().ToList();
        Assert.Equal([7_000m, 1_217.39m], runs.Select(r => r.GetProperty("net").GetDecimal()));
        Assert.Equal((16_434.78m, 6_565.22m), (paid.GetProperty("recovered").GetDecimal(), paid.GetProperty("owed").GetDecimal()));

        // Rejected, it can be made again: the same amounts, not twice.
        await Expect(await Post($"hr/payroll-runs/{runs[1].GetProperty("id").GetGuid()}/reject", new { remarks = "Wrong date" }, checker));
        paid = await Expect(await Post($"hr/leaving/{id}/final-pay", new { payDate = "2026-12-11" }));
        runs = [.. paid.GetProperty("finalRuns").EnumerateArray()];
        Assert.Equal([7_000m, 1_217.39m, 1_217.39m], runs.Select(r => r.GetProperty("net").GetDecimal()));
        foreach (var (final, journal) in new[] { (runs[0], 21_000m), (runs[2], 3_652.17m) })
        {
            var posted = await Expect(await Post($"hr/payroll-runs/{final.GetProperty("id").GetGuid()}/approve", new { }, checker));
            Assert.Equal(JsonValueKind.Null, posted.GetProperty("postingError").ValueKind);
            var entry = await Expect(await maker.GetAsync($"/api/v1/ledger/journals/{posted.GetProperty("journalId").GetGuid()}", Ct));
            Assert.Equal(journal, entry.GetProperty("lines").EnumerateArray().Sum(l => l.GetProperty("debit").GetDecimal()));
        }

        // E4 stays after all: November is still owed, December comes with everybody.
        await Expect(await Post($"hr/leaving/{other}/withdraw", new { reason = " " }), HttpStatusCode.BadRequest);
        var stays = await Expect(await Post($"hr/leaving/{other}/withdraw", new { reason = "Got a better offer here" }));
        Assert.Equal(["2026-11-01"], stays.GetProperty("toPay").EnumerateArray().Select(p => p.GetString()));
        stays = await Expect(await Post($"hr/leaving/{other}/final-pay", new { payDate = "2026-12-10" }));
        Assert.Equal(21_000m, stays.GetProperty("finalRuns")[0].GetProperty("net").GetDecimal());
        var december = await Expect(await maker.GetAsync("/api/v1/hr/payroll-runs/preview?period=2026-12-01&payDate=2026-12-31", Ct));
        Assert.Equal(["E1", "E2", "E4"], december.GetProperty("payslips").EnumerateArray().Select(p => p.GetProperty("employeeCode").GetString()));

        foreach (var sql in new[] { "UPDATE hr.departures SET last_day = '2027-01-01'", "UPDATE hr.clearance_items SET state = 'Open', amount = 0", "DELETE FROM hr.clearance_items", "DELETE FROM hr.departures" })
        {
            await using var scope = app.Services.CreateAsyncScope();
            await Assert.ThrowsAsync<PostgresException>(() => scope.ServiceProvider.GetRequiredService<HrDbContext>().Database.ExecuteSqlRawAsync(sql, Ct));
        }
    }
}
