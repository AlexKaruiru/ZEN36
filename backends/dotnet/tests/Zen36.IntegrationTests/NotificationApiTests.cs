using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity;
using Zen36.Modules.Identity.Application.Services;
using Zen36.SharedKernel;

namespace Zen36.IntegrationTests;

/// <summary>What waits and what was decided reaches the right people, once; dates are told; and one mail has it all.</summary>
[Trait("Category", "Integration")]
public sealed class NotificationApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    /// <summary>What the worker does every few seconds.</summary>
    private async Task Run(Func<NotificationDispatcher, Task> step)
    {
        using var actor = SystemActor.Begin("system:notifications");
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        await step(scope.ServiceProvider.GetRequiredService<NotificationDispatcher>());
    }

    private async Task<List<JsonElement>> Of(string user, bool unread = true, string? record = null) =>
    [
        .. (await Expect(await Client(user).GetAsync($"/api/v1/iam/notifications?unread={unread}", Ct))).EnumerateArray()
            .Where(n => record is null || n.GetProperty("recordType").GetString() == record),
    ];

    /// <summary>The list reads the records themselves, so it needs no run of the worker.</summary>
    /// <remarks>Really signed in: the test header alone gives every permission.</remarks>
    private async Task<List<JsonElement>> Waits(string user, bool mine = false)
    {
        var session = await Expect(await fixture.Factory.CreateClient().PostAsJsonAsync("/api/v1/iam/auth/login", new { userName = user, password = "123456" }, Ct));
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        return [.. (await Expect(await client.GetAsync($"/api/v1/iam/approvals?mine={mine}", Ct))).EnumerateArray()];
    }

    [Fact]
    public async Task Checkers_hear_what_waits_the_maker_what_was_decided_and_dates_are_told_once()
    {
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var seeded = await scope.ServiceProvider.GetRequiredService<DemoUserSeeder>().SeedAsync("123456", Ct);
            Assert.True(seeded.IsSuccess);
        }

        // The API's own worker could run between two steps below, and mail the first record before the second is there.
        await fixture.Factory.Services.GetServices<IHostedService>().Single(s => s.GetType().Name == "NotificationWorker").StopAsync(Ct);
        await Run(d => d.TellChangesAsync(Ct)); // the first run only notes the time
        var (maker, checker) = (Client("accountant"), Client("approver"));
        await Expect(await maker.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", isBase = true }, Ct), HttpStatusCode.Created);
        await Expect(await maker.PostAsJsonAsync("/api/v1/ledger/accounts", new { code = "2200", name = "VAT", type = "Liability" }, Ct), HttpStatusCode.Created);

        // By e-mail too, for one of them.
        Assert.Equal("App", (await Expect(await checker.GetAsync("/api/v1/iam/notifications/preferences", Ct))).GetProperty("approvals").GetString());
        await Expect(await checker.PutAsJsonAsync("/api/v1/iam/notifications/preferences", new { approvals = "Often", decisions = "App", reminders = "Off", tickets = "App" }, Ct), HttpStatusCode.BadRequest);
        var wish = await Expect(await checker.PutAsJsonAsync("/api/v1/iam/notifications/preferences", new { approvals = "AppAndMail", decisions = "App", reminders = "Off", tickets = "App" }, Ct));
        Assert.Equal(("AppAndMail", "approver@demo.zen36.test"), (wish.GetProperty("approvals").GetString(), wish.GetProperty("mailTo").GetString()));

        foreach (var code in new[] { "V16", "V8" })
        {
            await Expect(await maker.PostAsJsonAsync("/api/v1/ledger/tax-codes", new { code, name = "VAT", rate = 16m, outputAccountCode = "2200", inputAccountCode = "2200" }, Ct), HttpStatusCode.Created);
        }

        // The list of what waits: who may decide sees them, the maker under their own, others nothing.
        var list = await Waits("approver");
        Assert.Equal(["V16", "V8"], list.Select(w => w.GetProperty("number").GetString())); // oldest first
        Assert.Equal(("fin.tax_code", "VAT", "accountant", "/ledger/setup/tax-codes/V16"),
            (list[0].GetProperty("recordType").GetString(), list[0].GetProperty("about").GetString(), list[0].GetProperty("maker").GetString(), list[0].GetProperty("path").GetString()));
        Assert.Equal(2, (await Waits("admin")).Count);
        Assert.Empty(await Waits("accountant"));
        Assert.Equal(2, (await Waits("accountant", true)).Count);
        Assert.Empty((await Waits("hrofficer")).Concat(await Waits("approver", true)));

        // Twice at once and once more: still told once.
        await Task.WhenAll(Run(d => d.TellChangesAsync(Ct)), Run(d => d.TellChangesAsync(Ct)));
        await Run(d => d.TellChangesAsync(Ct));
        var waiting = await Of("approver", record: "fin.tax_code");
        Assert.Equal(["V16", "V8"], waiting.Select(n => n.GetProperty("number").GetString()).Order(StringComparer.Ordinal));
        Assert.Equal(("waiting", "accountant", "Approvals"), (waiting[0].GetProperty("kind").GetString(), waiting[0].GetProperty("actor").GetString(), waiting[0].GetProperty("category").GetString()));
        Assert.Contains(waiting, n => n.GetProperty("path").GetString() == "/ledger/setup/tax-codes/V16");
        Assert.Equal(2, (await Of("admin", record: "fin.tax_code")).Count); // has every permission
        Assert.Empty(await Of("accountant", record: "fin.tax_code")); // made them
        Assert.Empty(await Of("hrofficer", record: "fin.tax_code")); // may not

        // One mail with both, without a file, and no second one so soon.
        await Run(d => d.MailAsync(Ct));
        await Run(d => d.MailAsync(Ct));
        JsonElement mail = default;
        for (var i = 0; i < 60; i++)
        {
            mail = Assert.Single((await Expect(await checker.GetAsync("/api/v1/iam/mail", Ct))).EnumerateArray(), m => m.GetProperty("to").GetString() == "approver@demo.zen36.test");
            if (mail.GetProperty("status").GetString() == "Sent")
            {
                break;
            }

            await Task.Delay(500, Ct);
        }

        Assert.True(mail.GetProperty("status").GetString() == "Sent", mail.ToString());
        Assert.Equal(JsonValueKind.Null, mail.GetProperty("fileName").ValueKind);
        Assert.Contains("Tax code V16 from accountant waits for your approval", mail.GetProperty("body").GetString(), StringComparison.Ordinal);
        Assert.Contains("Tax code V8 ", mail.GetProperty("body").GetString(), StringComparison.Ordinal);
        await Expect(await checker.GetAsync($"/api/v1/iam/mail/{mail.GetProperty("id").GetGuid()}/file", Ct), HttpStatusCode.NotFound);

        // Decided: the maker hears why, and nobody else is asked any more.
        await Expect(await checker.PostAsJsonAsync("/api/v1/ledger/tax-codes/V16/approve", new { }, Ct));
        await Expect(await checker.PostAsJsonAsync("/api/v1/ledger/tax-codes/V8/return", new { remarks = "8% is only for fuel" }, Ct));
        Assert.Empty((await Waits("approver")).Concat(await Waits("accountant", true)));
        await Run(d => d.TellChangesAsync(Ct));
        Assert.Empty(await Of("admin", record: "fin.tax_code"));
        Assert.Equal(2, (await Of("admin", false, "fin.tax_code")).Count(n => n.GetProperty("closedAt").ValueKind != JsonValueKind.Null));
        var decided = await Of("accountant", record: "fin.tax_code");
        Assert.Equal([("V16", "approved", null), ("V8", "returned", "8% is only for fuel")],
            decided.Select(n => (n.GetProperty("number").GetString(), n.GetProperty("kind").GetString(), n.GetProperty("remarks").GetString())).OrderBy(n => n.Item1, StringComparer.Ordinal));

        // Read: only one's own.
        var id = decided[0].GetProperty("id").GetGuid();
        await Expect(await checker.PostAsJsonAsync("/api/v1/iam/notifications/read", new { ids = new[] { id } }, Ct));
        Assert.Equal(2, (await Of("accountant", record: "fin.tax_code")).Count);
        await Expect(await maker.PostAsJsonAsync("/api/v1/iam/notifications/read", new { ids = new[] { id } }, Ct));
        Assert.Single(await Of("accountant", record: "fin.tax_code"));
        Assert.Equal(0, (await Expect(await maker.PostAsJsonAsync("/api/v1/iam/notifications/read", new { }, Ct))).GetProperty("unread").GetInt32());

        // A date: to those who act on it, once; not to who wants none.
        var due = BusinessTime.DayOf(DateTimeOffset.UtcNow).AddDays(3);
        await Expect(await Client("legal").PostAsJsonAsync("/api/v1/legal/obligations", new { title = "Business permit", authority = "County", frequency = "Annually", firstDueDate = due }, Ct), HttpStatusCode.Created);
        await Run(d => d.TellRemindersAsync(Ct));
        await Run(d => d.TellRemindersAsync(Ct));
        var reminder = Assert.Single(await Of("legal"), n => n.GetProperty("kind").GetString() == "legal.obligation");
        Assert.Equal(("Business permit", due.ToString("yyyy-MM-dd")), (reminder.GetProperty("name").GetString(), reminder.GetProperty("due").GetString()));
        Assert.DoesNotContain(await Of("approver", false), n => n.GetProperty("category").GetString() == "Reminders");
    }

    [Fact]
    public async Task A_trial_with_a_real_server_writes_only_to_its_list()
    {
        await using var server = new FakeMailServer();
        var options = fixture.Factory.Services.GetRequiredService<IOptionsMonitor<MailOptions>>().CurrentValue;
        (options.OnlyTo, options.Host, options.Port, options.UseTls) = ("me@example.com", "127.0.0.1", server.Port, false);
        try
        {
            using var ann = Client("ann");
            foreach (var to in new[] { "customer@example.com", "me@example.com" })
            {
                using var form = new MultipartFormDataContent
                {
                    { new StringContent(to), "to" }, { new StringContent("Trial"), "subject" }, { new StringContent("Hello"), "body" }, { new StringContent(to), "reference" },
                    { new ByteArrayContent("%PDF-1.7 test"u8.ToArray()), "file", "a.pdf" },
                };
                await Expect(await ann.PostAsync("/api/v1/iam/mail", form, Ct), HttpStatusCode.Created);
            }

            for (var i = 0; i < 60; i++)
            {
                var rows = (await Expect(await ann.GetAsync("/api/v1/iam/mail", Ct))).EnumerateArray().Where(m => m.GetProperty("subject").GetString() == "Trial").ToList();
                if (rows.All(m => m.GetProperty("status").GetString() == "Sent"))
                {
                    break;
                }

                await Task.Delay(500, Ct);
            }

            Assert.Contains("me@example.com", Assert.Single(server.Messages), StringComparison.Ordinal);
        }
        finally
        {
            (options.OnlyTo, options.Host) = (string.Empty, string.Empty);
        }
    }
}
