using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Another system sends its records in its own words: mapped, saved once, refused ones wait for a person. As ImportHookApiTests in Java.</summary>
[Trait("Category", "Integration")]
public sealed class ImportHookApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string Fields = """
        [{"field":"code","from":"ref"},{"field":"name","from":"customer.name"},{"field":"currencyCode","from":"currency","value":"KES"},{"field":"receivableAccountCode","value":"1100"},
         {"field":"paymentTermsDays","from":"terms.0.days","value":"30"},{"field":"creditLimit","from":"limit"}]
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(string who, string method, string path, string? json, int status, string? code = null, string? key = null)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(who.StartsWith("zen36_", StringComparison.Ordinal) ? "X-Api-Key" : HttpCurrentUser.DevUserHeader, who);
        using var request = new HttpRequestMessage(new HttpMethod(method), $"/api/v1/{path}") { Content = json is null ? null : new StringContent(json, Encoding.UTF8, "application/json") };
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True((int)response.StatusCode == status, $"{method} {path}: {(int)response.StatusCode} {text}");
        var body = JsonDocument.Parse(text).RootElement.Clone();
        Assert.True(code is null || body.GetProperty("code").GetString() == code, text);
        return body;
    }

    private Task<JsonElement> Created(string path, string json) => Send("maker", "POST", path, json, 201);

    /// <summary>"Saved 2" or "Refused 1: 1 hook.missing".</summary>
    private static string Says(JsonElement d)
    {
        var problems = d.GetProperty("problems").EnumerateArray().Select(p => $"{p.GetProperty("row")} {p.GetProperty("code")}").ToList();
        return $"{d.GetProperty("status")} {d.GetProperty("rows")}" + (problems.Count == 0 ? "" : ": " + string.Join(", ", problems));
    }

    private async Task<string> AppKey(string code, string permissions)
    {
        var role = await Created("iam/roles", $$"""{"code":"{{code}}","name":"{{code}}","permissions":[{{permissions}}]}""");
        await Send("checker", "POST", $"iam/roles/{role.GetProperty("id")}/approve", "{}", 200);
        var app = await Created("iam/apps", $$"""{"code":"{{code}}","name":"{{code}}","roleCode":"{{code}}","requestsPerMinute":600}""");
        await Send("checker", "POST", $"iam/apps/{app.GetProperty("id")}/approve", "{}", 200);
        var key = await Created($"iam/apps/{app.GetProperty("id")}/keys", """{"validDays":30}""");
        return $"{app.GetProperty("id")} {key.GetProperty("key")}";
    }

    private async Task<bool> SqlRefused(string sql)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
            return false;
        }
        catch (PostgresException)
        {
            return true;
        }
    }

    [Fact]
    public async Task Records_of_another_system_come_in_once_and_refused_ones_wait_for_a_person()
    {
        await Created("ledger/accounts", """{"code":"1100","name":"Trade receivables","type":"Asset"}""");
        await Created("ledger/currencies", """{"code":"KES","name":"Kenya shilling","decimalPlaces":2,"isBase":true}""");
        var shop = (await AppKey("SHOP", "\"fin.ar.edit\",\"fin.ar.view\",\"inv.setup.edit\"")).Split(' ');
        var other = (await AppKey("OTHER", "\"fin.ar.edit\"")).Split(' ');
        var hooks = $"iam/apps/{shop[0]}/hooks";
        string Hook(string fields, string target = "customers", string active = "true") =>
            $$"""{"name":"New customers","target":"{{target}}","rowsAt":"data","fields":{{fields}},"isActive":{{active}}}""";

        var targets = (await Send("maker", "GET", "iam/import-targets", null, 200)).EnumerateArray().ToList();
        Assert.Contains("customers", targets.Select(t => t.GetProperty("code").GetString()));

        // A webhook that could never work is not made.
        await Send("maker", "POST", hooks, Hook(Fields, "nothing"), 400, "iam.hook_invalid");
        await Send("maker", "POST", hooks, Hook("""[{"field":"code","from":"ref"}]"""), 400, "iam.hook_field");
        await Send("maker", "POST", hooks, Hook("""[{"field":"codes","from":"ref"}]"""), 400, "iam.hook_field");
        await Send("maker", "POST", hooks, Hook("""[{"field":"code","from":"a..b"}]"""), 400, "iam.hook_field");
        await Send("maker", "POST", hooks, Hook(Fields, "suppliers"), 422, "iam.hook_not_allowed");

        // Trying an example shows how it is understood and saves nothing.
        var sample = """{"data":{"ref":" C1 ","customer":{"name":"Baraka Stores"},"limit":"1,250.50","terms":[{"days":14}]}}""";
        var trial = await Send("maker", "POST", hooks + "/try", $$"""{"target":"customers","rowsAt":"data","fields":{{Fields}},"sample":{{JsonSerializer.Serialize(sample)}}}""", 200);
        Assert.Equal(0, trial.GetProperty("problems").GetArrayLength());
        var row = trial.GetProperty("rows")[0];
        Assert.Equal(("C1", "KES", 14, 1250.50m), (row.GetProperty("code").GetString(), row.GetProperty("currencyCode").GetString(), row.GetProperty("paymentTermsDays").GetInt32(), row.GetProperty("creditLimit").GetDecimal()));
        await Send("maker", "POST", hooks + "/try", $$"""{"target":"customers","fields":{{Fields}},"sample":"hello"}""", 400, "iam.hook_body");
        await Send("maker", "GET", "ledger/ar/customers/C1", null, 404);

        const string items = """[{"field":"code","from":"ref"},{"field":"name","from":"ref"},{"field":"unit","value":"pcs"},{"field":"inventoryAccountCode","value":"1200"},{"field":"adjustmentAccountCode","value":"5900"},{"field":"tracksBatches","from":"fresh"}]""";
        const string fresh = """[{"ref":"A","fresh":true},{"ref":"B","fresh":"No"},{"ref":"C"},{"ref":"D","fresh":"soon"}]""";
        var goods = await Send("maker", "POST", hooks + "/try", $$"""{"target":"items","fields":{{items}},"sample":{{JsonSerializer.Serialize(fresh)}}}""", 200);
        Assert.Equal((true, false), (goods.GetProperty("rows")[0].GetProperty("tracksBatches").GetBoolean(), goods.GetProperty("rows")[1].GetProperty("tracksBatches").GetBoolean()));
        Assert.Equal((4, "hook.value"), (goods.GetProperty("problems")[0].GetProperty("row").GetInt32(), goods.GetProperty("problems")[0].GetProperty("code").GetString()));

        var hook = await Created(hooks, Hook(Fields));
        var address = hook.GetProperty("address").GetString()!["/api/v1/".Length..];
        var deliveries = $"{hooks}/{hook.GetProperty("id")}/deliveries";

        // Only the app it belongs to.
        await Send(other[1], "POST", address, sample, 404, "iam.hook_not_found");
        await Send("maker", "POST", address, sample, 404, "iam.hook_not_found");
        await Send(shop[1], "POST", address, "hello", 400, "iam.hook_body");

        // Saved in the app's name; the same again, with or without a key, is not saved twice; what was sent is gone.
        Assert.Equal("Saved 1", Says(await Send(shop[1], "POST", address, sample, 200)));
        var again = await Send(shop[1], "POST", address, sample, 200);
        Assert.Equal(("Saved 1", 1), (Says(again), again.GetProperty("tries").GetInt32()));
        Assert.Equal("Baraka Stores", (await Send(shop[1], "GET", "ledger/ar/customers/C1", null, 200)).GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, (await Send("maker", "GET", $"{deliveries}/{again.GetProperty("id")}", null, 200)).GetProperty("body").ValueKind);
        await Send("maker", "POST", $"{deliveries}/{again.GetProperty("id")}/retry", null, 422, "iam.hook_not_waiting");

        // One wrong row keeps the others out too. The other system is told, but not asked to send for ever.
        const string two = """{"data":[{"ref":"C2","customer":{"name":"Imani"},"currency":"USD"},{"ref":"C3","customer":{},"limit":"lots","terms":{"x":1}}]}""";
        Assert.Equal("Refused 2: 2 hook.missing, 2 hook.value", Says(await Send(shop[1], "POST", address, two, 200, key: "evt-1")));
        const string usd = """{"data":[{"ref":"C2","customer":{"name":"Imani"},"currency":"USD"},{"ref":"C3","customer":{"name":"Tumaini"}}]}""";
        var refused = await Send(shop[1], "POST", address, usd, 200, key: "evt-1"); // the same event, put right by the sender
        Assert.Equal(("Refused 2: 1 ledger.currency_not_found", 2), (Says(refused), refused.GetProperty("tries").GetInt32()));
        Assert.Equal("Refused 0: 1 hook.rows", Says(await Send(shop[1], "POST", address, """{"other":1}""", 200)));
        Assert.Equal(2, (await Send("maker", "GET", hooks, null, 200))[0].GetProperty("refused").GetInt32());

        // A person removes the cause and tries again: now in that person's name.
        var one = $"{deliveries}/{refused.GetProperty("id")}";
        Assert.Contains("Tumaini", (await Send("maker", "GET", one, null, 200)).GetProperty("body").GetString());
        await Created("ledger/currencies", """{"code":"USD","name":"US dollar","decimalPlaces":2,"isBase":false}""");
        var saved = await Send("maker", "POST", one + "/retry", null, 200);
        Assert.Equal(("Saved 2", "maker"), (Says(saved), saved.GetProperty("handledBy").GetString()));
        await Send("maker", "GET", "ledger/ar/customers/C3", null, 200);

        var waiting = (await Send("maker", "GET", deliveries + "?status=Refused", null, 200)).EnumerateArray().Single();
        Assert.Equal("Dismissed", (await Send("maker", "POST", $"{deliveries}/{waiting.GetProperty("id")}/dismiss", null, 200)).GetProperty("status").GetString());
        Assert.Equal(3, (await Send("maker", "GET", deliveries, null, 200)).GetArrayLength());

        // Another list needs another webhook; switched off it does not exist.
        await Send("maker", "PUT", $"{hooks}/{hook.GetProperty("id")}", Hook(Fields, "suppliers"), 422, "iam.hook_not_allowed");
        await Send("maker", "PUT", $"{hooks}/{hook.GetProperty("id")}", Hook(Fields, active: "false"), 200);
        await Send(shop[1], "POST", address, usd, 404, "iam.hook_not_found");

        Assert.True(await SqlRefused("UPDATE iam.import_deliveries SET status = 'Refused' WHERE status = 'Saved'"));
        Assert.True(await SqlRefused("DELETE FROM iam.import_deliveries"));
        Assert.True(await SqlRefused("UPDATE iam.import_hooks SET target = 'items'"));
    }
}
