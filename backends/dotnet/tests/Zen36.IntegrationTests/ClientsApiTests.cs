using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Clients.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Our clients over HTTP: a form saved half-way, finished, changed by two people at once, and the settings file from it.</summary>
[Trait("Category", "Integration")]
public sealed class ClientsApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string Clients = "/api/v1/clients";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(HttpMethod method, string path, object? body = null, HttpStatusCode expected = HttpStatusCode.OK, string user = "alice")
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{method} {path}: {(int)response.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    [Fact]
    public async Task From_a_half_filled_form_to_the_settings_file()
    {
        var options = await Send(HttpMethod.Get, $"{Clients}/options");
        var sold = options.GetProperty("modules").EnumerateArray().ToDictionary(m => m.GetProperty("code").GetString()!, m => m.GetProperty("needs").EnumerateArray().Select(n => n.GetString()).ToList());
        Assert.DoesNotContain("core", sold.Keys);
        Assert.DoesNotContain("clients", sold.Keys);
        Assert.Contains("inv", sold["proc"]);

        var made = await Send(HttpMethod.Post, Clients, new { code = "mwanga", name = "Mwanga Academy", setup = new { legalName = "Mwanga Academy Ltd", stack = "Java" } }, HttpStatusCode.Created);
        var one = $"{Clients}/{made.GetProperty("id").GetGuid()}";
        Assert.Equal(("MWANGA", "Preparing", 1), (made.GetProperty("code").GetString(), made.GetProperty("stage").GetString(), made.GetProperty("version").GetInt32()));
        Assert.Equal("clients.exists", (await Send(HttpMethod.Post, Clients, new { code = "MWANGA", name = "Again" }, HttpStatusCode.Conflict)).GetProperty("code").GetString());
        Assert.Contains("timeZone", (await Send(HttpMethod.Get, $"{one}/settings", null, HttpStatusCode.UnprocessableEntity)).GetProperty("detail").GetString(), StringComparison.Ordinal);

        object Setup(string zone) => new
        {
            legalName = "Mwanga Academy Ltd", stack = "Java", hosting = "Ours", country = "KE", contactName = "Head teacher", contactPhone = "0700000000", webAddress = "https://erp.mwanga.example",
            modules = new[] { "edu", "fin" }, currency = "KES", timeZone = zone, yearStartMonth = 1, oldSystem = "Excel", approvalsRequired = true,
        };
        object Change(int version, string zone, string stage = "Ready") => new { name = "Mwanga Academy", stage, version, setup = Setup(zone), note = "Agreed by phone" };
        await Send(HttpMethod.Put, one, Change(1, "Mars/Base"), HttpStatusCode.BadRequest);
        await Send(HttpMethod.Put, one, new { name = "Mwanga Academy", stage = "Live", version = 1, setup = new { stack = "Java" } }, HttpStatusCode.UnprocessableEntity);
        await Send(HttpMethod.Put, one, Change(1, "Africa/Nairobi"));
        Assert.Equal("clients.changed_meanwhile", (await Send(HttpMethod.Put, one, Change(1, "Africa/Kampala"), HttpStatusCode.Conflict, "bob")).GetProperty("code").GetString());
        var now = await Send(HttpMethod.Put, one, Change(2, "Africa/Kampala", "Live"), user: "bob");
        Assert.Empty(now.GetProperty("missing").EnumerateArray());
        var last = now.GetProperty("versions")[0];
        Assert.Equal((3, "bob", "Agreed by phone"), (last.GetProperty("number").GetInt32(), last.GetProperty("savedBy").GetString(), last.GetProperty("note").GetString()));
        Assert.Equal(["stage: Ready > Live", "timeZone: Africa/Nairobi > Africa/Kampala"],
            last.GetProperty("changes").EnumerateArray().Select(c => $"{c.GetProperty("field").GetString()}: {c.GetProperty("from").GetString()} > {c.GetProperty("to").GetString()}").Order(StringComparer.Ordinal));

        var file = await Send(HttpMethod.Get, $"{one}/settings");
        Assert.Equal("application-local.yml", file.GetProperty("fileName").GetString());
        Assert.Contains("\"time-zone\": \"Africa/Kampala\"", file.GetProperty("content").GetString(), StringComparison.Ordinal);
        Assert.Equal("Live", (await Send(HttpMethod.Get, Clients))[0].GetProperty("stage").GetString());

        // What was saved stays as it was.
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ClientsDbContext>();
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlAsync($"UPDATE clients.client_versions SET note = 'other'", Ct));
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlAsync($"DELETE FROM clients.clients", Ct));
    }
}
