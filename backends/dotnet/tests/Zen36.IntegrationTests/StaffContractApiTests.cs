using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Hr.Infrastructure;
using Zen36.SharedKernel.Notifications;

namespace Zen36.IntegrationTests;

/// <summary>Contracts, renewal and probation; suspension on part of the pay; sign-in closed while suspended and after leaving; coming back.</summary>
[Trait("Category", "Integration")]
public sealed class StaffContractApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string Password = "Root-pass-2026x";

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
    public async Task Contracts_suspension_and_coming_back()
    {
        await using var app = fixture.Factory.WithWebHostBuilder(_ => { });
        var maker = app.CreateClient();
        maker.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, "maker");
        Task<HttpResponseMessage> Post(string path, object body) => maker.PostAsJsonAsync($"/api/v1/{path}", body, Ct);
        Task<HttpResponseMessage> Put(string path, object body) => maker.PutAsJsonAsync($"/api/v1/{path}", body, Ct);
        async Task<JsonElement> Get(string path) => await Expect(await maker.GetAsync($"/api/v1/{path}", Ct));
        foreach (var (code, type) in new[] { ("2300", "Liability"), ("6000", "Expense") })
        {
            await Expect(await Post("ledger/accounts", new { code, name = $"Account {code}", type }), HttpStatusCode.Created);
        }

        await Expect(await Post("ledger/currencies", new { code = "KES", name = "Kenya shilling", decimalPlaces = 2, isBase = true }), HttpStatusCode.Created);
        foreach (var code in new[] { "E1", "E2", "E3" })
        {
            await Expect(await Post("hr/employees", new { code, name = $"Person {code}", hireDate = "2025-01-01", basicSalary = 21_000 }), HttpStatusCode.Created);
        }

        // A contract for a time, with probation.
        object Contract(string kind, string startsOn, string? endsOn, string? probationEndsOn = null) => new { employeeCode = "E1", kind, startsOn, endsOn, probationEndsOn };
        await Expect(await Post("hr/contracts", Contract("Permanent", "2025-01-01", "2026-12-31")), HttpStatusCode.BadRequest, "hr.invalid");
        await Expect(await Post("hr/contracts", Contract("FixedTerm", "2025-01-01", null)), HttpStatusCode.BadRequest, "hr.invalid");
        await Expect(await Post("hr/contracts", Contract("FixedTerm", "2025-01-01", "2026-12-31", "2026-01-01")), HttpStatusCode.BadRequest, "hr.invalid"); // more than twelve months
        await Expect(await Post("hr/contracts", Contract("FixedTerm", "2024-12-31", "2026-12-31")), HttpStatusCode.BadRequest, "hr.invalid"); // before they came
        var first = await Expect(await Post("hr/contracts", Contract("FixedTerm", "2025-01-01", "2030-12-31", "2025-06-30")), HttpStatusCode.Created);
        var firstId = first.GetProperty("id").GetGuid();
        Assert.Equal(("CON-000001", "Running", true), (first.GetProperty("number").GetString(), first.GetProperty("state").GetString(), first.GetProperty("isLatest").GetBoolean()));
        Assert.Equal(["E2", "E3"], (await Get("hr/contracts")).GetProperty("without").EnumerateArray().Select(w => w.GetProperty("employeeCode").GetString()));

        // Reminders: probation nobody decided on, and a contract that ends.
        async Task<IReadOnlyList<(string, string, DateOnly)>> Reminders(DateOnly today)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var all = new List<Reminder>();
            foreach (var source in scope.ServiceProvider.GetServices<IReminderSource>())
            {
                all.AddRange(await source.DueAsync(today, Ct));
            }

            return [.. all.Where(r => r.Kind.StartsWith("hr.", StringComparison.Ordinal)).Select(r => (r.Kind, r.Number, r.Due))];
        }

        Assert.Equal([("hr.probation", "CON-000001", new(2025, 6, 30))], await Reminders(new(2025, 6, 1)));
        await Expect(await Post($"hr/contracts/{firstId}/confirm", new { confirmedOn = "2024-06-30" }), HttpStatusCode.BadRequest, "hr.invalid");
        await Expect(await Post($"hr/contracts/{firstId}/confirm", new { confirmedOn = "2025-06-30" }));
        await Expect(await Post($"hr/contracts/{firstId}/confirm", new { confirmedOn = "2025-06-30" }), HttpStatusCode.Conflict, "hr.contract_confirmed");
        Assert.Empty(await Reminders(new(2025, 6, 1)));
        Assert.Equal([("hr.contract", "CON-000001", new(2030, 12, 31))], await Reminders(new(2030, 12, 1)));

        // The next contract takes over from its first day; the one before is history, until the next is cancelled.
        await Expect(await Post("hr/contracts", Contract("Permanent", "2025-01-01", null)), HttpStatusCode.BadRequest, "hr.invalid");
        var second = await Expect(await Post("hr/contracts", Contract("Permanent", "2026-07-01", null)), HttpStatusCode.Created);
        var mine = (await Get("hr/contracts?employee=e1")).GetProperty("contracts").EnumerateArray().ToList();
        Assert.Equal(["CON-000002", "CON-000001"], mine.Select(c => c.GetProperty("number").GetString()));
        Assert.Equal(("Replaced", "2026-06-30"), (mine[1].GetProperty("state").GetString(), mine[1].GetProperty("lastDay").GetString()));
        Assert.Empty(await Reminders(new(2030, 12, 1)));
        await Expect(await Put($"hr/contracts/{firstId}", Contract("FixedTerm", "2025-01-01", "2030-12-31", "2025-06-30")), HttpStatusCode.Conflict, "hr.contract_closed");
        await Expect(await Post($"hr/contracts/{second.GetProperty("id").GetGuid()}/cancel", new { reason = "Wrong person" }));
        mine = [.. (await Get("hr/contracts?employee=E1")).GetProperty("contracts").EnumerateArray()];
        Assert.Equal(["Cancelled", "Running"], mine.Select(c => c.GetProperty("state").GetString()));

        // An ended contract does not end the work by itself: HR sees who works on without one.
        var ended = await Expect(await Put($"hr/contracts/{firstId}", Contract("FixedTerm", "2025-01-01", "2025-12-31", "2025-06-30")));
        Assert.Equal(("Ended", true), (ended.GetProperty("state").GetString(), ended.GetProperty("stillHere").GetBoolean()));

        // The company's form is uploaded once; the signed copy is kept with its contract, also when that is history.
        MultipartFormDataContent Paper(string fileName, string? name = null, string content = "stamped")
        {
            var form = new MultipartFormDataContent { { new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(content)), "file", fileName } };
            if (name is not null)
            {
                form.Add(new StringContent(name), "name");
            }

            return form;
        }

        const string Templates = "/api/v1/hr/contract-templates";
        var signedUrl = $"/api/v1/hr/contracts/{firstId}/files";
        await Expect(await maker.PostAsync(Templates, Paper("form.docx"), Ct), HttpStatusCode.BadRequest, "hr.invalid"); // no name
        await Expect(await maker.PostAsync(Templates, Paper("form.html", "Form"), Ct), HttpStatusCode.BadRequest, "hr.invalid");
        await Expect(await maker.PostAsync(signedUrl, Paper("empty.pdf", content: ""), Ct), HttpStatusCode.BadRequest, "hr.invalid");
        await Expect(await maker.PostAsync($"/api/v1/hr/contracts/{Guid.NewGuid()}/files", Paper("signed.pdf"), Ct), HttpStatusCode.NotFound);
        var form = await Expect(await maker.PostAsync(Templates, Paper("form.docx", "Fixed term"), Ct), HttpStatusCode.Created);
        var signed = await Expect(await maker.PostAsync(signedUrl, Paper("signed.pdf"), Ct), HttpStatusCode.Created);
        Assert.Equal(["Fixed term"], (await Get("hr/contract-templates")).EnumerateArray().Select(f => f.GetProperty("name").GetString()));
        Assert.Equal(["signed.pdf"], (await Get("hr/contracts?employee=E1")).GetProperty("contracts").EnumerateArray().SelectMany(c => c.GetProperty("files").EnumerateArray()).Select(f => f.GetProperty("fileName").GetString()));
        var signedFile = await maker.GetAsync($"/api/v1/hr/contract-files/{signed.GetProperty("id").GetGuid()}", Ct);
        Assert.Equal(("stamped", "attachment"), (await signedFile.Content.ReadAsStringAsync(Ct), signedFile.Content.Headers.ContentDisposition?.DispositionType));
        var formUrl = $"/api/v1/hr/contract-files/{form.GetProperty("id").GetGuid()}";
        Assert.Equal(HttpStatusCode.NoContent, (await maker.DeleteAsync(formUrl, Ct)).StatusCode);
        await Expect(await maker.GetAsync(formUrl, Ct), HttpStatusCode.NotFound);

        // E2 is suspended on half pay. November 2026 has 21 working days, 11 of them from the 16th on.
        object Suspend(string fromDate, int payPercent, bool closeSignIn = false, string employeeCode = "E2", string? reason = "Cash missing") =>
            new { employeeCode, fromDate, expectedUntil = "2026-12-04", payPercent, closeSignIn, reason };
        await Expect(await Post("hr/suspensions", Suspend("2026-11-16", 101)), HttpStatusCode.BadRequest, "hr.invalid");
        await Expect(await Post("hr/suspensions", Suspend("2026-11-16", 50, reason: " ")), HttpStatusCode.BadRequest, "hr.invalid");
        var suspension = await Expect(await Post("hr/suspensions", Suspend("2026-11-16", 50)), HttpStatusCode.Created);
        var id = suspension.GetProperty("id").GetGuid();
        await Expect(await Post("hr/suspensions", Suspend("2026-12-01", 0)), HttpStatusCode.Conflict, "hr.suspension_clash");
        Assert.Contains(("hr.suspension", "SUS-000001", new(2026, 12, 4)), await Reminders(new(2026, 11, 28)));
        var day = await Get("hr/attendance/days/2026-11-17/employees/E2");
        Assert.Equal("Suspended", day.GetProperty("day").GetProperty("status").GetString());
        var run = await Expect(await Post("hr/payroll-runs", new { period = "2026-11-01", payDate = "2026-11-30" }), HttpStatusCode.Created);
        var slips = run.GetProperty("payslips").EnumerateArray().ToDictionary(p => p.GetProperty("employeeCode").GetString()!);
        Assert.Equal((15_500m, 5.5m), (slips["E2"].GetProperty("basic").GetDecimal(), slips["E2"].GetProperty("suspendedDays").GetDecimal()));
        Assert.Equal((21_000m, 0m), (slips["E1"].GetProperty("basic").GetDecimal(), slips["E1"].GetProperty("suspendedDays").GetDecimal()));
        await Expect(await Put($"hr/suspensions/{id}", Suspend("2026-11-16", 0)), HttpStatusCode.Conflict, "hr.suspension_pay_fixed");
        await Expect(await Put($"hr/suspensions/{id}", Suspend("2026-11-16", 50, reason: "Cash missing at the till")));
        await Expect(await Post($"hr/suspensions/{id}/end", new { endedOn = "2026-11-15", outcome = "Cleared" }), HttpStatusCode.BadRequest, "hr.invalid");
        // Entered after the payroll of its month: nothing was kept back, so the part can still be corrected.
        var late = (await Expect(await Post("hr/suspensions", Suspend("2026-11-30", 50, employeeCode: "E1")), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        Assert.False((await Expect(await Put($"hr/suspensions/{late}", Suspend("2026-11-30", 0)))).GetProperty("months")[0].GetProperty("counted").GetBoolean());
        await Expect(await Post($"hr/suspensions/{late}/cancel", new { reason = "Wrong person" }));
        suspension = await Expect(await Post($"hr/suspensions/{id}/end", new { endedOn = "2026-12-04", outcome = "Cleared", note = "Nothing found" }));
        Assert.Equal((5.5m, 5_500m), (suspension.GetProperty("months")[0].GetProperty("days").GetDecimal(), suspension.GetProperty("months")[0].GetProperty("withheld").GetDecimal()));
        await Expect(await Post($"hr/suspensions/{id}/cancel", new { reason = "Mistake" }), HttpStatusCode.Conflict, "hr.suspension_closed");
        await Expect(await Post("hr/suspensions", Suspend("2026-12-04", 0)), HttpStatusCode.Conflict, "hr.suspension_clash");

        // E3 has a user. Suspended they cannot sign in or go on with a session; after the last day neither.
        var visitor = app.CreateClient();
        await Expect(await visitor.PostAsJsonAsync("/api/v1/iam/bootstrap", new { setupToken = "integration-setup-token", userName = "boss", email = "boss@example.test", displayName = "Boss", password = Password }, Ct), HttpStatusCode.Created);
        Task<HttpResponseMessage> Login() => visitor.PostAsJsonAsync("/api/v1/iam/auth/login", new { userName = "boss", password = Password }, Ct);
        await Expect(await Put("hr/clock/staff/E3", new { userName = "boss", phone = "+254712345678", mayWorkRemotely = false }));
        var tokens = await Expect(await Login());
        var boss = app.CreateClient();
        boss.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GetProperty("accessToken").GetString());
        await Expect(await boss.PostAsJsonAsync("/api/v1/hr/contracts", new { employeeCode = "E3", kind = "Permanent", startsOn = "2025-01-01" }, Ct), HttpStatusCode.UnprocessableEntity, "hr.own_record");
        var own = await Expect(await Post("hr/contracts", new { employeeCode = "E3", kind = "Permanent", startsOn = "2025-01-01" }), HttpStatusCode.Created);
        await Expect(await boss.PostAsync($"/api/v1/hr/contracts/{own.GetProperty("id").GetGuid()}/files", Paper("mine.pdf"), Ct), HttpStatusCode.UnprocessableEntity, "hr.own_record");
        await Expect(await boss.PostAsJsonAsync("/api/v1/hr/suspensions", Suspend("2026-12-01", 100, employeeCode: "E3"), Ct), HttpStatusCode.UnprocessableEntity, "hr.own_record");
        var out1 = await Expect(await Post("hr/suspensions", Suspend("2026-12-01", 100, true, "E3")), HttpStatusCode.Created);
        await Expect(await Login(), HttpStatusCode.Unauthorized, "iam.account_closed");
        await Expect(await visitor.PostAsJsonAsync("/api/v1/iam/auth/refresh", new { refreshToken = tokens.GetProperty("refreshToken").GetString() }, Ct), HttpStatusCode.Unauthorized);
        await Expect(await Post($"hr/suspensions/{out1.GetProperty("id").GetGuid()}/cancel", new { reason = "Wrong person" }));
        await Expect(await Login());

        await Expect(await Put("hr/employees/E3/tax-numbers", new { kraPin = "A012345678B", idNumber = "12345678" }));
        object Back(string code, string hireDate) => new { code, hireDate, jobTitle = "Supervisor", basicSalary = 30_000 };
        await Expect(await Post("hr/employees/E3/rehire", Back("E4", "2026-12-15")), HttpStatusCode.Conflict, "hr.not_left");
        await Expect(await Put("hr/employees/E3", new { name = "Person E3", exitDate = "2026-11-30", basicSalary = 21_000 }));
        await Expect(await Login(), HttpStatusCode.Unauthorized, "iam.account_closed");
        await Expect(await Post("hr/employees/E3/rehire", Back("E1", "2026-12-15")), HttpStatusCode.Conflict, "hr.employee_exists");
        var back = await Expect(await Post("hr/employees/E3/rehire", Back("E4", "2026-12-15")), HttpStatusCode.Created);
        Assert.Equal(("E3", "Person E3", "A012345678B"),
            (back.GetProperty("previousCode").GetString(), back.GetProperty("name").GetString(), back.GetProperty("taxNumbers").GetProperty("kraPin").GetString()));
        await Expect(await Post("hr/employees/E3/rehire", Back("E5", "2026-12-15")), HttpStatusCode.Conflict, "hr.already_back");
        await Expect(await Login()); // the user came along
        Assert.Equal("2026-11-30", (await Get("hr/employees/E3")).GetProperty("exitDate").GetString()); // the old record stays as it was

        foreach (var sql in new[]
        {
            "UPDATE hr.staff_contracts SET note = 'x' WHERE cancelled_at IS NOT NULL", "DELETE FROM hr.staff_contracts", "UPDATE hr.suspensions SET pay_percent = 100",
            "DELETE FROM hr.suspensions", "UPDATE hr.employees SET previous_code = NULL", "UPDATE hr.contract_files SET file_name = 'other.pdf'",
        })
        {
            await using var scope = app.Services.CreateAsyncScope();
            await Assert.ThrowsAsync<PostgresException>(() => scope.ServiceProvider.GetRequiredService<HrDbContext>().Database.ExecuteSqlRawAsync(sql, Ct));
        }
    }
}
