using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Desk.Application;
using Zen36.Modules.Desk.Infrastructure;
using Zen36.Modules.Identity.Application.Services;
using Zen36.SharedKernel;

namespace Zen36.IntegrationTests;

/// <summary>Staff tickets over HTTP as signed-in demo users: who sees and may do what, lateness, news, files and ranking.</summary>
[Trait("Category", "Integration")]
public sealed class DeskApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string Tickets = "/api/v1/desk/tickets";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> SignIn(string user)
    {
        var client = fixture.Factory.CreateClient();
        var session = await Expect(await client.PostAsJsonAsync("/api/v1/iam/auth/login", new { userName = user, password = "123456" }, Ct));
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode} {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task Run<T>(Func<T, Task> step)
        where T : notnull
    {
        using var actor = SystemActor.Begin(DeskDeadlines.Actor);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        await step(scope.ServiceProvider.GetRequiredService<T>());
    }

    private static async Task<List<string?>> News(HttpClient user) =>
    [
        .. (await Expect(await user.GetAsync("/api/v1/iam/notifications", Ct))).EnumerateArray().Where(n => n.GetProperty("category").GetString() == "Tickets")
            .Select(n => n.GetProperty("kind").GetString()).Order(StringComparer.Ordinal),
    ];

    private static Task<HttpResponseMessage> Say(HttpClient user, string path, string text) => user.PostAsJsonAsync(path, new { text }, Ct);

    [Fact]
    public async Task A_ticket_from_the_first_word_to_the_ranking()
    {
        await Run<DemoUserSeeder>(async s => Assert.True((await s.SeedAsync("123456", Ct)).IsSuccess));
        await Run<NotificationDispatcher>(d => d.TellChangesAsync(Ct)); // the first run only notes the time
        var (hr, maker, helper, other, boss) = (await SignIn("hrofficer"), await SignIn("accountant"), await SignIn("store"), await SignIn("cashier"), await SignIn("manager"));

        // Setup: only by whom it is for.
        await Expect(await maker.GetAsync("/api/v1/desk/categories", Ct), HttpStatusCode.Forbidden);
        await Expect(await hr.PostAsJsonAsync("/api/v1/desk/categories", new { name = "IT", escalateTo = "nobody", isActive = true }, Ct), HttpStatusCode.BadRequest);
        var it = (await Expect(await hr.PostAsJsonAsync("/api/v1/desk/categories", new { name = "IT", escalateTo = "manager", isActive = true }, Ct), HttpStatusCode.Created)).GetProperty("id").GetGuid();
        await Expect(await hr.PostAsJsonAsync("/api/v1/desk/categories", new { name = "IT", escalateTo = "manager", isActive = true }, Ct), HttpStatusCode.Conflict);
        await Expect(await hr.PutAsJsonAsync("/api/v1/desk/severities/High", new { meaning = "One person cannot work", answerHours = 3, resolveHours = 9 }, Ct));
        var hours = await Expect(await hr.GetAsync("/api/v1/desk/working-hours", Ct));
        Assert.Equal(("Monday", "08:00:00"), (hours.GetProperty("days")[0].GetProperty("day").GetString(), hours.GetProperty("days")[0].GetProperty("from").GetString()));
        foreach (var name in new[] { "Jamhuri Day", "Independence Day" }) // renamed: the same date again
        {
            hours = await Expect(await hr.PutAsJsonAsync("/api/v1/desk/working-hours", new { days = hours.GetProperty("days"), closedDays = new[] { new { date = "2027-12-12", name } } }, Ct));
            Assert.Equal(name, Assert.Single(hours.GetProperty("closedDays").EnumerateArray()).GetProperty("name").GetString());
        }

        // Stages: the client's own names and order.
        var stages = (await Expect(await hr.GetAsync("/api/v1/desk/stages", Ct))).EnumerateArray().Select(s => (JsonElement?)s).ToList();
        Assert.Equal(8, stages.Count);
        object Keep(JsonElement? s, string? name = null, bool? isActive = null, string? kind = null) => new
        {
            id = s!.Value.GetProperty("id").GetGuid(), name = name ?? s.Value.GetProperty("name").GetString(), kind = kind ?? s.Value.GetProperty("kind").GetString(), isActive = isActive ?? s.Value.GetProperty("isActive").GetBoolean(),
        };
        await Expect(await maker.PutAsJsonAsync("/api/v1/desk/stages", stages.Select(s => Keep(s)), Ct), HttpStatusCode.Forbidden);
        await Expect(await hr.PutAsJsonAsync("/api/v1/desk/stages", stages.Select(s => Keep(s, isActive: false)), Ct), HttpStatusCode.BadRequest);
        await Expect(await hr.PutAsJsonAsync("/api/v1/desk/stages", stages.Skip(1).Select(s => Keep(s)), Ct), HttpStatusCode.BadRequest);
        await Expect(await hr.PutAsJsonAsync("/api/v1/desk/stages", stages.Where((_, i) => i != 6).Select(s => Keep(s)), Ct), HttpStatusCode.Conflict); // one is missing
        await Expect(await hr.PutAsJsonAsync("/api/v1/desk/stages", stages.Select((s, i) => Keep(s, kind: i == 6 ? "Closed" : null)), Ct), HttpStatusCode.BadRequest);
        var saved = await Expect(await hr.PutAsJsonAsync("/api/v1/desk/stages", stages.Select((s, i) => i == 6 ? Keep(s, "Quality check") : Keep(s)).Append(new { name = "Waiting for parts", kind = "InProgress", isActive = true }), Ct));
        Assert.Equal(["New", "Assigned", "In progress", "Reopened", "Resolved", "Support testing", "Quality check", "Closed", "Waiting for parts"], saved.EnumerateArray().Select(s => s.GetProperty("name").GetString()));
        var stageIds = saved.EnumerateArray().ToDictionary(s => s.GetProperty("name").GetString()!, s => s.GetProperty("id").GetGuid());
        Task<HttpResponseMessage> Move(HttpClient user, string url, string stage, string? text = null) => user.PostAsJsonAsync($"{url}/move", new { stageId = stageIds[stage], text }, Ct);

        // Made for someone, passed on, seen by those on it only.
        object New(string title, string? to) => new { title, categoryId = it, severity = "High", assignedTo = to };
        await Expect(await maker.PostAsJsonAsync(Tickets, New(" ", null), Ct), HttpStatusCode.BadRequest);
        var t = await Expect(await maker.PostAsJsonAsync(Tickets, New("Printer is broken", "store"), Ct), HttpStatusCode.Created);
        var one = $"{Tickets}/{t.GetProperty("id").GetGuid()}";
        Assert.True(t.GetProperty("can").GetProperty("edit").GetBoolean());
        await Expect(await other.GetAsync(one, Ct), HttpStatusCode.NotFound);
        Assert.Empty((await Expect(await other.GetAsync(Tickets, Ct))).EnumerateArray());
        await Expect(await helper.PutAsJsonAsync(one, New("Mine now", null), Ct), HttpStatusCode.Forbidden);
        await Expect(await Move(maker, one, "In progress"), HttpStatusCode.Forbidden);
        await Expect(await helper.PostAsJsonAsync($"{one}/assign", new { assignedTo = "cashier", note = "She has the key" }, Ct));
        await Expect(await helper.GetAsync(one, Ct)); // had it: still sees it
        await Expect(await Move(other, one, "In progress"));
        await Expect(await Move(other, one, "Waiting for parts", "Ordered today"));

        // Words and files.
        var comment = await Expect(await Say(other, $"{one}/comments", "Looking at it"), HttpStatusCode.Created);
        MultipartFormDataContent File(string name) => new() { { new ByteArrayContent("picture"u8.ToArray()), "file", name }, { new StringContent(comment.GetProperty("id").GetString()!), "commentId" } };
        await Expect(await other.PostAsync($"{one}/files", File("run.exe"), Ct), HttpStatusCode.BadRequest);
        using (var large = new MultipartFormDataContent { { new ByteArrayContent(new byte[(50 * 1024 * 1024) + 1]), "file", "long.mp4" } })
        {
            var refused = await Expect(await other.PostAsync($"{one}/files", large, Ct), HttpStatusCode.BadRequest);
            Assert.Equal("The file is larger than 50 MB.", refused.GetProperty("detail").GetString());
        }

        var file = await Expect(await other.PostAsync($"{one}/files", File("jam.png"), Ct), HttpStatusCode.Created);
        var fileUrl = $"{one}/files/{file.GetProperty("id").GetGuid()}";
        Assert.Equal("picture", await maker.GetStringAsync(fileUrl, Ct));
        Assert.Equal("picture", await hr.GetStringAsync(fileUrl, Ct)); // sees all
        await Expect(await maker.DeleteAsync(fileUrl, Ct), HttpStatusCode.Forbidden);
        await Expect(await other.DeleteAsync(fileUrl, Ct), HttpStatusCode.NoContent);
        await Expect(await maker.GetAsync(fileUrl, Ct), HttpStatusCode.NotFound);

        // Late: noted once, and the category's person hears.
        await Run<DeskDbContext>(db => db.Database.ExecuteSqlAsync($"UPDATE desk.tickets SET due_at = now() - interval '1 minute' WHERE number = {t.GetProperty("number").GetString()}", Ct));
        await Run<DeskDeadlines>(d => d.RunAsync(Ct));
        await Run<DeskDeadlines>(d => d.RunAsync(Ct));
        t = await Expect(await boss.GetAsync(one, Ct));
        Assert.True(t.GetProperty("late").GetBoolean() && t.GetProperty("escalated").GetBoolean());
        Assert.Equal(["Created", "Assigned", "Started", "Moved", "Commented", "FileAdded", "FileRemoved", "Escalated"], t.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("kind").GetString()));

        await Expect(await Move(other, one, "Resolved", "Paper removed"));
        t = await Expect(await Move(other, one, "Quality check"));
        Assert.Equal(("Testing", "Quality check"), (t.GetProperty("status").GetString(), t.GetProperty("stage").GetString()));
        await Run<DeskDbContext>(db => db.Database.ExecuteSqlAsync($"UPDATE desk.tickets SET stage_since = now() - interval '30 days' WHERE number = {t.GetProperty("number").GetString()}", Ct));
        await Run<DeskDeadlines>(d => d.RunAsync(Ct)); // what is being tested does not close by itself
        await Expect(await other.PostAsJsonAsync($"{one}/assign", new { assignedTo = "store" }, Ct));
        await Expect(await Move(helper, one, "Closed"), HttpStatusCode.Forbidden);
        await Expect(await Move(helper, one, "Reopened"), HttpStatusCode.BadRequest);
        t = await Expect(await Move(helper, one, "Reopened", "Jams again"));
        Assert.Equal("cashier", t.GetProperty("assignedTo").GetString()); // back to who solved it
        await Expect(await Move(other, one, "Resolved", "New roller"));
        Assert.Contains("Closed", (await Expect(await maker.GetAsync(one, Ct))).GetProperty("moves").EnumerateArray().Select(m => m.GetProperty("name").GetString()));
        await Run<DeskDbContext>(db => db.Database.ExecuteSqlAsync($"UPDATE desk.tickets SET stage_since = now() - interval '8 days' WHERE number = {t.GetProperty("number").GetString()}", Ct));
        await Run<DeskDeadlines>(d => d.RunAsync(Ct));
        t = await Expect(await maker.GetAsync(one, Ct));
        Assert.Equal(("Closed", 0), (t.GetProperty("stage").GetString(), t.GetProperty("moves").GetArrayLength())); // by itself
        await Expect(await Move(maker, one, "Reopened", "Again"), HttpStatusCode.UnprocessableEntity);
        await Expect(await Say(maker, $"{one}/comments", "Thanks"), HttpStatusCode.UnprocessableEntity);
        await Expect(await maker.DeleteAsync(one, Ct), HttpStatusCode.UnprocessableEntity);

        // Nobody has it: the category's person hears at once. A deleted one is gone, its history is not.
        var second = await Expect(await maker.PostAsJsonAsync(Tickets, New("Wrong", null), Ct), HttpStatusCode.Created);
        await Run<DeskDbContext>(db => db.Database.ExecuteSqlAsync($"UPDATE desk.tickets SET answer_by = now() - interval '1 minute' WHERE number = {second.GetProperty("number").GetString()}", Ct));
        await Run<DeskDeadlines>(d => d.RunAsync(Ct));
        await Run<DeskDeadlines>(d => d.RunAsync(Ct));
        await Run<NotificationDispatcher>(d => d.TellChangesAsync(Ct));
        await Run<NotificationDispatcher>(d => d.TellChangesAsync(Ct));
        Assert.Equal(["ticket.comment", "ticket.resolved", "ticket.resolved"], await News(maker));
        Assert.Equal(["ticket.assigned", "ticket.assigned"], await News(helper));
        Assert.Equal(["ticket.assigned", "ticket.escalated", "ticket.reopened"], await News(other));
        Assert.Equal(["ticket.answer_late", "ticket.escalated", "ticket.unassigned"], await News(boss));
        var gone = second.GetProperty("id").GetGuid();
        await Expect(await boss.DeleteAsync($"{Tickets}/{gone}", Ct), HttpStatusCode.UnprocessableEntity);
        await Expect(await maker.DeleteAsync($"{Tickets}/{gone}", Ct), HttpStatusCode.NoContent);
        await Expect(await maker.GetAsync($"{Tickets}/{gone}", Ct), HttpStatusCode.NotFound);
        await Run<DeskDbContext>(async db => Assert.Equal(3, await db.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM desk.ticket_events WHERE ticket_id = {gone}").SingleAsync(Ct)));
        Assert.Empty((await Expect(await maker.GetAsync(Tickets, Ct))).EnumerateArray());
        Assert.Single((await Expect(await maker.GetAsync(Tickets + "?withClosed=true", Ct))).EnumerateArray());

        // How they did.
        var today = BusinessTime.DayOf(DateTimeOffset.UtcNow);
        var span = $"from={today.AddDays(-2):yyyy-MM-dd}&to={today.AddDays(2):yyyy-MM-dd}";
        await Expect(await maker.GetAsync($"/api/v1/desk/performance?{span}", Ct), HttpStatusCode.Forbidden);
        await Expect(await hr.GetAsync("/api/v1/desk/performance", Ct), HttpStatusCode.BadRequest);
        await Expect(await hr.GetAsync("/api/v1/desk/performance?from=9999-12-30&to=9999-12-31", Ct), HttpStatusCode.BadRequest);
        var row = Assert.Single((await Expect(await hr.GetAsync($"/api/v1/desk/performance?{span}", Ct))).EnumerateArray());
        Assert.Equal((1, "cashier", 1, 1, 0m, 1),
            (row.GetProperty("rank").GetInt32(), row.GetProperty("person").GetString(), row.GetProperty("solved").GetInt32(), row.GetProperty("late").GetInt32(), row.GetProperty("onTimePercent").GetDecimal(), row.GetProperty("reopened").GetInt32()));
    }
}
