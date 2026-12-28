using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity;
using Zen36.Modules.Identity.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Papers by e-mail: queued, sent in the background (here to a folder), kept, and the address of a customer.</summary>
[Trait("Category", "Integration")]
public sealed class MailApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode expected)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{(int)response.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static MultipartFormDataContent Form(string to, string reference, string file = "%PDF-1.7 test") => new()
    {
        { new StringContent(to), "to" }, { new StringContent("Invoice " + reference), "subject" }, { new StringContent("Habari,\nplease find it attached."), "body" },
        { new StringContent(reference), "reference" }, { new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes(file)), "file", reference + ".pdf" },
    };

    [Fact]
    public async Task A_paper_is_queued_sent_and_kept_as_it_was()
    {
        using var ann = Client("ann");
        var setup = await Expect(await ann.GetAsync("/api/v1/iam/mail/setup", Ct), HttpStatusCode.OK);
        Assert.True(setup.GetProperty("ready").GetBoolean() && setup.GetProperty("toFolder").GetBoolean());

        await Expect(await ann.PostAsync("/api/v1/iam/mail", Form("nobody", "INV-9"), Ct), HttpStatusCode.BadRequest);
        await Expect(await ann.PostAsync("/api/v1/iam/mail", Form("pay@lakeside.co.ke", "INV-9", "MZ"), Ct), HttpStatusCode.BadRequest);
        var sent = await Expect(await ann.PostAsync("/api/v1/iam/mail", Form("pay@lakeside.co.ke; boss@lakeside.co.ke", "INV-1"), Ct), HttpStatusCode.Created);
        Assert.Equal("Queued", sent.GetProperty("status").GetString());

        var row = await Outcome(ann, "INV-1");
        Assert.True(row.GetProperty("status").GetString() == "Sent", row.ToString());
        Assert.Equal(("pay@lakeside.co.ke, boss@lakeside.co.ke", 1, "ann"), (row.GetProperty("to").GetString(), row.GetProperty("attempts").GetInt32(), row.GetProperty("createdBy").GetString()));
        var eml = await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Path.Combine(fixture.FilesPath, "mail"), "*.eml")), Ct);
        Assert.Contains("boss@lakeside.co.ke", eml, StringComparison.Ordinal);
        Assert.Contains("INV-1.pdf", eml, StringComparison.Ordinal);

        var id = row.GetProperty("id").GetGuid();
        Assert.Equal("%PDF-1.7 test", await (await ann.GetAsync($"/api/v1/iam/mail/{id}/file", Ct)).Content.ReadAsStringAsync(Ct));
        await Expect(await ann.PostAsync($"/api/v1/iam/mail/{id}/retry", null, Ct), HttpStatusCode.Conflict);

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync($"UPDATE iam.mail_messages SET subject = 'x' WHERE id = {id}", Ct));
        await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlAsync($"DELETE FROM iam.mail_messages WHERE id = {id}", Ct));
    }

    private static async Task<JsonElement> Outcome(HttpClient client, string reference)
    {
        JsonElement row = default;
        for (var i = 0; i < 60; i++)
        {
            row = Assert.Single((await Expect(await client.GetAsync("/api/v1/iam/mail?reference=" + reference, Ct), HttpStatusCode.OK)).EnumerateArray());
            if (row.GetProperty("status").GetString() != "Queued" || row.GetProperty("lastError").ValueKind != JsonValueKind.Null)
            {
                break;
            }

            await Task.Delay(500, Ct);
        }

        return row;
    }

    [Fact]
    public async Task It_goes_through_a_mail_server_and_a_refused_address_waits_for_a_person()
    {
        await using var server = new FakeMailServer { Refuse = "gone@lakeside.co.ke" };
        var options = fixture.Factory.Services.GetRequiredService<IOptionsMonitor<MailOptions>>().CurrentValue;
        var folder = options.PickupFolder;
        (options.PickupFolder, options.Host, options.Port, options.UseTls) = (string.Empty, "127.0.0.1", server.Port, false);
        try
        {
            using var ann = Client("ann");
            await Expect(await ann.PostAsync("/api/v1/iam/mail", Form("gone@lakeside.co.ke", "INV-2"), Ct), HttpStatusCode.Created);
            var row = await Outcome(ann, "INV-2");
            Assert.Equal(("Failed", 1), (row.GetProperty("status").GetString(), row.GetProperty("attempts").GetInt32()));
            Assert.Contains("gone@lakeside.co.ke", row.GetProperty("lastError").GetString(), StringComparison.Ordinal);
            Assert.Empty(server.Messages);

            // The mailbox is back: a person sends it again.
            server.Refuse = null;
            await Expect(await ann.PostAsync($"/api/v1/iam/mail/{row.GetProperty("id").GetGuid()}/retry", null, Ct), HttpStatusCode.OK);
            for (var i = 0; i < 60 && server.Messages.Count == 0; i++)
            {
                await Task.Delay(500, Ct);
            }

            var message = Assert.Single(server.Messages);
            Assert.Contains("Subject: Invoice INV-2", message, StringComparison.Ordinal);
            Assert.Contains("filename=INV-2.pdf", message, StringComparison.Ordinal);

            // Nobody answers: it stays in the queue for the next try.
            options.Port = 1;
            await Expect(await ann.PostAsync("/api/v1/iam/mail", Form("pay@lakeside.co.ke", "INV-3"), Ct), HttpStatusCode.Created);
            row = await Outcome(ann, "INV-3");
            Assert.Equal(("Queued", 1), (row.GetProperty("status").GetString(), row.GetProperty("attempts").GetInt32()));
        }
        finally
        {
            (options.PickupFolder, options.Host) = (folder, string.Empty);
        }
    }

    [Fact]
    public async Task A_customer_and_a_supplier_keep_their_address()
    {
        using var ann = Client("ann");
        await ann.PostAsJsonAsync("/api/v1/ledger/currencies", new { code = "KES", name = "Kenya shilling", isBase = true }, Ct);
        await ann.PostAsJsonAsync("/api/v1/ledger/accounts", new { code = "1190", name = "Mail debtors", type = "Asset", currencyCode = "KES" }, Ct);
        await ann.PostAsJsonAsync("/api/v1/ledger/accounts", new { code = "2190", name = "Mail creditors", type = "Liability", currencyCode = "KES" }, Ct);
        foreach (var (path, account, value) in new[] { ("ar/customers", "receivableAccountCode", "1190"), ("ap/suppliers", "payableAccountCode", "2190") })
        {
            var party = new Dictionary<string, object?> { ["code"] = "MAIL", ["name"] = "Lakeside", ["currencyCode"] = "KES", [account] = value, ["paymentTermsDays"] = 30, ["email"] = "wrong" };
            await Expect(await ann.PostAsJsonAsync("/api/v1/ledger/" + path, party, Ct), HttpStatusCode.BadRequest);
            party["email"] = " pay@lakeside.co.ke";
            await Expect(await ann.PostAsJsonAsync("/api/v1/ledger/" + path, party, Ct), HttpStatusCode.BadRequest);
            party["email"] = "pay@lakeside.co.ke";
            Assert.Equal("pay@lakeside.co.ke", (await Expect(await ann.PostAsJsonAsync("/api/v1/ledger/" + path, party, Ct), HttpStatusCode.Created)).GetProperty("email").GetString());
            var changed = await Expect(await ann.PutAsJsonAsync($"/api/v1/ledger/{path}/MAIL", new { name = "Lakeside", paymentTermsDays = 30, email = "" }, Ct), HttpStatusCode.OK);
            Assert.Equal(JsonValueKind.Null, changed.GetProperty("email").ValueKind);
        }
    }
}
