using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using Zen36.Modules.Hr.Infrastructure;
using Zen36.Modules.Identity.Application.Services;

namespace Zen36.IntegrationTests;

/// <summary>Leave and attendance over HTTP as signed-in demo users: asking, approving, balances, and every way of clocking in.</summary>
[Trait("Category", "Integration")]
public sealed class LeaveAttendanceApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string Leave = "/api/v1/hr/leave";
    private const string Attendance = "/api/v1/hr/attendance";
    private const string Clock = "/api/v1/hr/clock";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK, string? code = null)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode} {text}");
        var json = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        if (code is not null)
        {
            Assert.Equal(code, json.GetProperty("code").GetString());
        }

        return json;
    }

    private static async Task<HttpClient> SignIn(WebApplicationFactory<Program> app, string user)
    {
        var client = app.CreateClient();
        var session = await Expect(await client.PostAsJsonAsync("/api/v1/iam/auth/login", new { userName = user, password = "123456" }, Ct));
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<bool> SqlRefused(IServiceProvider services, string sql)
    {
        await using var scope = services.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<HrDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    private static decimal Of(JsonElement year, string what) => year.GetProperty("balances").EnumerateArray().Single(b => b.GetProperty("typeCode").GetString() == "AL").GetProperty(what).GetDecimal();

    [Fact]
    public async Task Leave_and_every_way_of_clocking_in()
    {
        await using var app = fixture.Factory.WithWebHostBuilder(b =>
        {
            foreach (var way in new[] { "Pin", "Biometric", "Ussd" })
            {
                b.UseSetting($"Hr:ClockWith:{way}", "true");
            }
        });
        await using (var scope = app.Services.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<DemoUserSeeder>().SeedAsync("123456", Ct)).IsSuccess);
        }

        var (admin, hr, cashier, store, approver, viewer) =
            (await SignIn(app, "admin"), await SignIn(app, "hrofficer"), await SignIn(app, "cashier"), await SignIn(app, "store"), await SignIn(app, "approver"), await SignIn(app, "viewer"));
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3));
        foreach (var (staffNo, name) in new[] { ("E1", "Achieng"), ("E2", "Baraka"), ("E3", "Hawa") })
        {
            await Expect(await hr.PostAsJsonAsync("/api/v1/hr/employees", new { code = staffNo, name, department = (string?)null, jobTitle = (string?)null, hireDate = "2020-01-06", exitDate = (string?)null, basicSalary = 1000 }, Ct), HttpStatusCode.Created);
        }

        // Linked to who they sign in as.
        await Expect(await cashier.GetAsync($"{Leave}/mine?year=2027", Ct), HttpStatusCode.UnprocessableEntity, "hr.not_linked");
        Task<HttpResponseMessage> Link(string code, object body) => hr.PutAsJsonAsync($"{Clock}/staff/{code}", body, Ct);
        await Expect(await Link("E1", new { userName = "nobody", mayWorkRemotely = false }), HttpStatusCode.NotFound);
        await Expect(await Link("E1", new { userName = "cashier", phone = "+254712000001", deviceNumber = "7", mayWorkRemotely = false, pin = "4821" }));
        await Expect(await Link("E2", new { userName = "cashier", mayWorkRemotely = false }), HttpStatusCode.Conflict, "hr.taken");
        await Expect(await Link("E2", new { userName = "store", mayWorkRemotely = true }));
        await Expect(await Link("E3", new { userName = "hrofficer", mayWorkRemotely = false }));

        // Set-up: 2027-12-13 is a Monday.
        var week = await Expect(await cashier.GetAsync("/api/v1/hr/work-week", Ct));
        await Expect(await cashier.PutAsJsonAsync("/api/v1/hr/work-week", week, Ct), HttpStatusCode.Forbidden);
        foreach (var name in new[] { "Jamhuri", "Jamhuri Day (Monday)" }) // renamed: the same date again
        {
            week = await Expect(await hr.PutAsJsonAsync("/api/v1/hr/work-week", new { days = week.GetProperty("days"), holidays = new[] { new { date = "2027-12-13", name, everyYear = false } } }, Ct));
            Assert.Equal(name, Assert.Single(week.GetProperty("holidays").EnumerateArray()).GetProperty("name").GetString());
        }

        var annual = new { code = "al", name = "Annual leave", daysPerYear = 5, isPaid = true, countsAllDays = false, carryOverDays = 2.5 };
        await Expect(await hr.PostAsJsonAsync($"{Leave}/types", annual, Ct), HttpStatusCode.Created);
        await Expect(await hr.PostAsJsonAsync($"{Leave}/types", annual, Ct), HttpStatusCode.Conflict);
        await Expect(await viewer.PostAsJsonAsync($"{Leave}/types", annual, Ct), HttpStatusCode.Forbidden);

        // Asking: days are counted without weekend and holiday; parts of one day go together up to the day.
        var days = await Expect(await cashier.GetAsync($"{Leave}/days?typeCode=AL&from=2027-12-10&to=2027-12-14", Ct));
        Assert.Equal((2m, 1), (days.GetProperty("days").GetDecimal(), days.GetProperty("holidays").GetArrayLength()));
        Task<HttpResponseMessage> Ask(HttpClient who, string from, string to, decimal portion = 1, string? startTime = null) =>
            who.PostAsJsonAsync($"{Leave}/mine", new { typeCode = "AL", from, to, portion, startTime, reason = "Family" }, Ct);
        var first = (await Expect(await Ask(cashier, "2027-12-10", "2027-12-14"), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await Expect(await Ask(cashier, "2027-12-14", "2027-12-14", 0.25m), HttpStatusCode.Conflict, "hr.leave_clash");
        await Expect(await Ask(cashier, "2027-12-15", "2027-12-15", 0.25m, "08:00:00"), HttpStatusCode.Created);
        await Expect(await Ask(cashier, "2027-12-15", "2027-12-15", 0.5m, "13:00:00"), HttpStatusCode.Created);
        await Expect(await Ask(cashier, "2027-12-15", "2027-12-15", 0.5m), HttpStatusCode.Conflict, "hr.leave_clash");
        await Expect(await Ask(cashier, "2027-11-01", "2027-11-03"), HttpStatusCode.UnprocessableEntity, "hr.leave_not_enough"); // 2.25 left
        var both = await Task.WhenAll(Ask(cashier, "2027-11-01", "2027-11-02"), Ask(cashier, "2027-11-08", "2027-11-09")); // at the same moment: only one fits
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity], both.Select(r => r.StatusCode).Order());

        // Approval: by somebody else, never one's own, also when HR entered it.
        await Expect(await cashier.PostAsJsonAsync($"{Leave}/requests/{first}/approve", new { }, Ct), HttpStatusCode.Forbidden);
        await Expect(await store.GetAsync($"{Leave}/requests/{first}", Ct), HttpStatusCode.NotFound);
        await Expect(await approver.PostAsJsonAsync($"{Leave}/requests/{first}/approve", new { remarks = "Enjoy" }, Ct));
        await Expect(await Link("E2", new { userName = "approver", mayWorkRemotely = true }));
        var entered = (await Expect(await hr.PostAsJsonAsync($"{Leave}/requests", new { employeeCode = "E2", typeCode = "AL", from = "2027-03-01", to = "2027-03-01" }, Ct), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await Expect(await approver.PostAsJsonAsync($"{Leave}/requests/{entered}/approve", new { }, Ct), HttpStatusCode.UnprocessableEntity, "hr.own_leave");
        await Expect(await Link("E2", new { userName = "store", mayWorkRemotely = true }));
        await Expect(await admin.PostAsJsonAsync($"{Leave}/requests/{entered}/reject", new { remarks = "Stock count" }, Ct));

        var mine = await Expect(await cashier.GetAsync($"{Leave}/mine?year=2027", Ct));
        Assert.Equal((5m, 2m, 2.75m, 0.25m), (Of(mine, "entitled"), Of(mine, "taken"), Of(mine, "waiting"), Of(mine, "left")));
        await Expect(await hr.PostAsJsonAsync($"{Leave}/adjustments", new { employeeCode = "E1", typeCode = "AL", year = 2027, days = 1.5, reason = "Worked on a Sunday" }, Ct));
        await Expect(await cashier.PostAsJsonAsync($"{Leave}/requests/{first}/cancel", new { reason = "Plans changed" }, Ct));
        await Expect(await cashier.PostAsJsonAsync($"{Leave}/requests/{first}/cancel", new { }, Ct), HttpStatusCode.Conflict);
        Assert.Equal(3.75m, Of(await Expect(await viewer.GetAsync($"{Leave}/balances/E1?year=2027", Ct)), "left"));

        // Carried over, twice the same: at most 2.5 days each for three people.
        for (var i = 0; i < 2; i++)
        {
            var carried = await Expect(await hr.PostAsync($"{Leave}/carry-over/{today.Year - 1}", null, Ct));
            Assert.Equal((3, 7.5m), (carried.GetProperty("employees").GetInt32(), carried.GetProperty("days").GetDecimal()));
        }

        Assert.Equal(2.5m, Of(await Expect(await hr.GetAsync($"{Leave}/balances/E3?year={today.Year}", Ct)), "adjusted"));

        // Every day is a working day from here on, whenever the test runs.
        var always = Enum.GetNames<DayOfWeek>().Select(day => new { day, from = "08:00:00", to = "17:00:00" });
        await Expect(await hr.PutAsJsonAsync("/api/v1/hr/work-week", new { days = always, holidays = Array.Empty<object>() }, Ct));
        await Expect(await hr.PostAsJsonAsync($"{Clock}/places", new { code = "HQ", name = "Head office", latitude = -1.2864, longitude = 36.8172, radiusMeters = 100, scanNeedsLocation = true }, Ct), HttpStatusCode.Created);

        // By location: at the office, or anywhere for who may.
        Task<HttpResponseMessage> In(HttpClient who, object body) => who.PostAsJsonAsync($"{Attendance}/mine", body, Ct);
        await Expect(await In(cashier, new { direction = "In" }), HttpStatusCode.BadRequest, "hr.location_needed");
        await Expect(await In(cashier, new { direction = "In", latitude = -4.0435, longitude = 39.6682, accuracyMeters = 20 }), HttpStatusCode.UnprocessableEntity, "hr.too_far");
        await Expect(await In(cashier, new { direction = "Out", latitude = -1.2865, longitude = 36.8172, accuracyMeters = 20 }), HttpStatusCode.Conflict, "hr.already_clocked");
        await Expect(await In(cashier, new { direction = "In", latitude = -1.2865, longitude = 36.8172, accuracyMeters = 20 }), HttpStatusCode.Created);
        await Expect(await In(store, new { direction = "In", latitude = -4.0435, longitude = 39.6682, accuracyMeters = 20, note = "At the port" }), HttpStatusCode.Created);

        // The code on the screen, only together with the place.
        await Expect(await cashier.GetAsync($"{Clock}/places/HQ/screen", Ct), HttpStatusCode.Forbidden);
        var screen = await Expect(await hr.GetAsync($"{Clock}/places/HQ/screen", Ct));
        var code = screen.GetProperty("code").GetString();
        await Expect(await In(cashier, new { direction = "Out", placeCode = "HQ", code = "AAAAAAAA", latitude = -1.2864, longitude = 36.8172 }), HttpStatusCode.UnprocessableEntity, "hr.clock_code_expired");
        await Expect(await In(cashier, new { direction = "Out", placeCode = "HQ", code, latitude = -4.0435, longitude = 39.6682 }), HttpStatusCode.UnprocessableEntity, "hr.too_far");
        await Expect(await In(cashier, new { direction = "Out", placeCode = "HQ", code, latitude = -1.2864, longitude = 36.8172 }), HttpStatusCode.Created);

        // PIN on the shared tablet.
        Task<HttpResponseMessage> Pin(string pin, string direction) => hr.PostAsJsonAsync($"{Clock}/pin", new { placeCode = "HQ", staffNumber = "7", pin, direction }, Ct);
        await Expect(await Pin("0000", "In"), HttpStatusCode.UnprocessableEntity, "hr.pin_wrong");
        Assert.Equal("Achieng", (await Expect(await Pin("4821", "In"), HttpStatusCode.Created)).GetProperty("employeeName").GetString());

        // USSD: known by the phone number, the gateway by its key.
        var gateway = (await Expect(await hr.PostAsJsonAsync($"{Clock}/devices", new { code = "USSD", name = "USSD", kind = "Ussd", placeCode = (string?)null }, Ct), HttpStatusCode.Created)).GetProperty("key").GetString();
        var outside = app.CreateClient();
        async Task<string> Dial(string phone, string text, string? key = null, HttpStatusCode expected = HttpStatusCode.OK)
        {
            var answer = await outside.PostAsync($"{Clock}/ussd/USSD?key={key ?? gateway}", new FormUrlEncodedContent(new Dictionary<string, string> { ["sessionId"] = "1", ["phoneNumber"] = phone, ["text"] = text }), Ct);
            Assert.Equal(expected, answer.StatusCode);
            return await answer.Content.ReadAsStringAsync(Ct);
        }

        await Dial("+254712000001", "", "wrong", HttpStatusCode.Unauthorized);
        Assert.StartsWith("CON Hello Achieng", await Dial("+254712000001", ""), StringComparison.Ordinal);
        Assert.StartsWith("END Clocked out at", await Dial("+254712000001", "2"), StringComparison.Ordinal);
        Assert.StartsWith("END You are not clocked in", await Dial("+254712000001", "2"), StringComparison.Ordinal);
        Assert.Contains("Annual leave:", await Dial("+254712000001", "3"));
        Assert.StartsWith("END This phone number is not registered", await Dial("+254799999999", ""), StringComparison.Ordinal);

        // A fingerprint reader: yesterday in, twice the same finger, out; sent again; one it does not know.
        var reader = (await Expect(await hr.PostAsJsonAsync($"{Clock}/devices", new { code = "GATE", name = "Gate", kind = "Biometric", placeCode = "HQ" }, Ct), HttpStatusCode.Created)).GetProperty("key").GetString()!;
        var yesterday = today.AddDays(-1);
        object Seen(string staffNumber, string time, string? externalId) => new { staffNumber, at = $"{yesterday:yyyy-MM-dd}T{time}+03:00", externalId };
        var batch = new { events = new[] { Seen("E3", "17:00:00", "3"), Seen("E3", "09:00:00", "1"), Seen("E3", "09:00:20", "2"), Seen("99", "09:00:00", "4") } };
        async Task<JsonElement> Send(string key, HttpStatusCode expected = HttpStatusCode.OK)
        {
            using var call = new HttpRequestMessage(HttpMethod.Post, $"{Clock}/devices/GATE/events") { Content = JsonContent.Create(batch) };
            call.Headers.Add("X-Device-Key", key);
            return await Expect(await outside.SendAsync(call, Ct), expected);
        }

        await Send("wrong", HttpStatusCode.Unauthorized);
        var sent = await Send(reader);
        Assert.Equal((2, 1, 3), (sent.GetProperty("accepted").GetInt32(), sent.GetProperty("repeated").GetInt32(), sent.GetProperty("refused")[0].GetProperty("index").GetInt32()));
        Assert.Equal((0, 3), ((sent = await Send(reader)).GetProperty("accepted").GetInt32(), sent.GetProperty("repeated").GetInt32()));
        var renewed = (await Expect(await hr.PostAsync($"{Clock}/devices/GATE/key", null, Ct))).GetProperty("key").GetString()!;
        await Send(reader, HttpStatusCode.Unauthorized);
        await Send(renewed);

        // What the day was, and HR's word on it.
        await Expect(await cashier.GetAsync($"{Attendance}/days/{yesterday:yyyy-MM-dd}", Ct), HttpStatusCode.Forbidden);
        async Task<List<string?>> Statuses() =>
            [.. (await Expect(await viewer.GetAsync($"{Attendance}/days/{yesterday:yyyy-MM-dd}", Ct))).GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("day").GetProperty("status").GetString())];
        Assert.Equal(["Absent", "Absent", "Late"], await Statuses());
        var one = $"{Attendance}/days/{yesterday:yyyy-MM-dd}/employees";
        await Expect(await hr.PutAsJsonAsync($"{one}/E3/mark", new { mark = "Present" }, Ct), HttpStatusCode.BadRequest); // herself
        await Expect(await hr.PutAsJsonAsync($"{one}/E2/mark", new { mark = "Excused", note = "Training" }, Ct));
        await Expect(await hr.PostAsJsonAsync($"{Attendance}/employees/E1/events", new { at = $"{yesterday:yyyy-MM-dd}T08:00:00+03:00", direction = "In", note = "Reader was off" }, Ct), HttpStatusCode.Created);
        Assert.Equal(["Present", "Excused", "Late"], await Statuses());
        var added = (await Expect(await viewer.GetAsync($"{one}/E1", Ct))).GetProperty("events")[0];
        await Expect(await hr.PostAsJsonAsync($"{Attendance}/events/{added.GetProperty("id").GetGuid()}/void", new { reason = "Was not there" }, Ct));
        await Expect(await hr.PutAsJsonAsync($"{one}/E2/mark", new { mark = (string?)null }, Ct));
        Assert.Equal(["Absent", "Absent", "Late"], await Statuses());

        var where = (await Expect(await viewer.GetAsync($"{Attendance}/days/{today:yyyy-MM-dd}/employees/E2", Ct))).GetProperty("events")[0];
        Assert.Equal(("Remote", "At the port"), (where.GetProperty("method").GetString(), where.GetProperty("note").GetString()));
        Assert.InRange(where.GetProperty("distanceMeters").GetInt32(), 435_000, 445_000);
        var month = new DateOnly(yesterday.Year, yesterday.Month, 1);
        var row = (await Expect(await viewer.GetAsync($"{Attendance}/months/{month:yyyy-MM-dd}", Ct))).EnumerateArray().Single(r => r.GetProperty("employeeCode").GetString() == "E3");
        Assert.Equal((1, 1, 8m), (row.GetProperty("present").GetInt32(), row.GetProperty("late").GetInt32(), row.GetProperty("hours").GetDecimal()));
        var state = await Expect(await store.GetAsync($"{Attendance}/mine?period={today:yyyy-MM}-01", Ct));
        Assert.True(state.GetProperty("clockedIn").GetBoolean());
        Assert.Equal(["Scan", "AtPlace", "Remote"], state.GetProperty("methods").EnumerateArray().Select(m => m.GetString()));

        // Switched off: refused, whoever asks.
        await using (var without = fixture.Factory.WithWebHostBuilder(b => b.UseSetting("Hr:ClockWith:AtPlace", "false").UseSetting("Hr:ClockWith:Remote", "false").UseSetting("Hr:ClockWith:App", "true")))
        {
            var plain = await SignIn(without, "cashier");
            await Expect(await plain.PostAsJsonAsync($"{Attendance}/mine", new { direction = "In", latitude = -1.2864, longitude = 36.8172 }, Ct), HttpStatusCode.Created);
            var kept = (await Expect(await viewer.GetAsync($"{Attendance}/days/{today:yyyy-MM-dd}/employees/E1", Ct))).GetProperty("events").EnumerateArray().Last();
            Assert.Equal(("App", JsonValueKind.Null), (kept.GetProperty("method").GetString(), kept.GetProperty("latitude").ValueKind));
            using var call = new HttpRequestMessage(HttpMethod.Post, $"{Clock}/devices/GATE/events") { Content = JsonContent.Create(batch) };
            call.Headers.Add("X-Device-Key", renewed);
            await Expect(await without.CreateClient().SendAsync(call, Ct), HttpStatusCode.UnprocessableEntity, "hr.clock_method_off");
        }

        // Cancelled while it waited: nobody has to decide on it any more.
        async Task<List<string>> Waiting() => [.. (await Expect(await admin.GetAsync("/api/v1/iam/approvals", Ct))).EnumerateArray()
            .Where(w => w.GetProperty("recordType").GetString() == "hr.leave_request").Select(w => w.GetProperty("path").GetString()!)];
        var waiting = await Waiting();
        await Expect(await hr.PostAsJsonAsync($"{Leave}/requests/{waiting[0].Split('/')[^1]}/cancel", new { reason = "Plans changed" }, Ct));
        Assert.Equal(waiting.Skip(1), await Waiting());

        // The database keeps it so, and no secret is in the audit log.
        foreach (var sql in new[]
        {
            "UPDATE hr.clock_events SET clocked_at = now()", "DELETE FROM hr.clock_events", "UPDATE hr.leave_requests SET days = 1", "DELETE FROM hr.leave_requests",
            "UPDATE hr.leave_adjustments SET days = 9 WHERE NOT is_carry_over",
        })
        {
            Assert.True(await SqlRefused(app.Services, sql), sql);
        }

        await using var check = app.Services.CreateAsyncScope();
        Assert.Equal(0, await check.ServiceProvider.GetRequiredService<HrDbContext>().Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM hr.audit_log WHERE new_values::text ~ 'ScanSecret|KeyHash|\"Hash\"'").SingleAsync(Ct));
    }
}
