using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Identity.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>Outside systems with a key: approval first, only the role's rights (never approving), limit, addresses, withdrawal, and the SQL guards.</summary>
[Trait("Category", "Integration")]
public sealed class ConnectedAppApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient With(string header, string value)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(header, value);
        return client;
    }

    private HttpClient Dev(string user) => With(HttpCurrentUser.DevUserHeader, user);

    private static async Task<JsonElement> Expect(HttpResponseMessage response, int status, string? code = null)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True((int)response.StatusCode == status, $"{(int)response.StatusCode}: {text}");
        var body = text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        Assert.True(code is null || body.GetProperty("code").GetString() == code, text);
        return body;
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
    public async Task An_app_calls_with_its_key_and_nothing_more()
    {
        const string apps = "/api/v1/iam/apps";
        HttpClient maker = Dev("maker"), checker = Dev("checker");

        async Task<JsonElement> Role(string code, params string[] permissions)
        {
            var role = await Expect(await maker.PostAsJsonAsync("/api/v1/iam/roles", new { code, name = code, permissions }, Ct), 201);
            return await Expect(await checker.PostAsJsonAsync($"/api/v1/iam/roles/{role.GetProperty("id")}/approve", new { }, Ct), 200);
        }

        object App(string code, string role, int limit = 100, params string[] addresses) =>
            new { code, name = "Web shop", contact = "shop@example.com", roleCode = role, requestsPerMinute = limit, allowedAddresses = addresses };

        await Role("SHOP", "fin.accounts.view", "fin.accounts.edit", "fin.setup.approve", "core.users.view");
        await Role("ALL", "*");
        await Expect(await maker.PostAsJsonAsync(apps, App("SHOP", "NOPE"), Ct), 404, "iam.role_not_found");
        await Expect(await maker.PostAsJsonAsync(apps, App("SHOP", "ALL"), Ct), 400, "iam.app_role_too_wide");
        await Expect(await maker.PostAsJsonAsync(apps, App("SHOP", "SHOP", 0), Ct), 400, "iam.app_invalid");
        await Expect(await maker.PostAsJsonAsync(apps, App("SHOP", "SHOP", 5, "10.0.0"), Ct), 400, "iam.app_address_invalid");
        await Expect(await maker.PostAsJsonAsync(apps, App("SHOP", "SHOP", 5, "10.0.0.0/64"), Ct), 400, "iam.app_address_invalid");

        var app = await Expect(await maker.PostAsJsonAsync(apps, App("shop", "shop"), Ct), 201);
        var one = $"{apps}/{app.GetProperty("id")}";
        Assert.Equal("app:shop", app.GetProperty("signsAs").GetString());
        Assert.Contains("fin.setup.approve", app.GetProperty("permissionsLeftOut").EnumerateArray().Select(p => p.GetString()));
        await Expect(await maker.PostAsJsonAsync(apps, App("SHOP", "SHOP"), Ct), 409, "iam.app_exists");

        // No key before a second person has agreed.
        await Expect(await maker.PostAsJsonAsync($"{one}/keys", new { validDays = 90 }, Ct), 422, "iam.app_not_approved");
        await Expect(await maker.PostAsJsonAsync($"{one}/approve", new { }, Ct), 422);
        await Expect(await checker.PostAsJsonAsync($"{one}/approve", new { }, Ct), 200);
        await Expect(await maker.PostAsJsonAsync($"{one}/keys", new { validDays = 0 }, Ct), 400, "iam.app_key_days");
        var made = await Expect(await maker.PostAsJsonAsync($"{one}/keys", new { validDays = 90 }, Ct), 201);
        var key = made.GetProperty("key").GetString()!;
        var shop = With("X-Api-Key", key);

        // What the role says, recorded under the app's name; never approving or managing users.
        await Expect(await shop.PostAsJsonAsync("/api/v1/ledger/accounts", new { code = "1990", name = "Shop clearing", type = "Asset" }, Ct), 201);
        await Expect(await shop.GetAsync("/api/v1/iam/users", Ct), 403);
        await Expect(await shop.GetAsync(apps, Ct), 403);
        await Expect(await shop.GetAsync("/api/v1/inv/items", Ct), 403);
        shop.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, "admin"); // no help
        await Expect(await shop.GetAsync("/api/v1/iam/users", Ct), 403);
        await Expect(await With("X-Api-Key", key[..^1] + (key[^1] == '0' ? '1' : '0')).GetAsync("/api/v1/ledger/accounts", Ct), 401, "iam.app_key_invalid");
        await Expect(await With("X-Api-Key", "hello").GetAsync("/api/v1/ledger/accounts", Ct), 401, "iam.app_key_invalid");

        // A second key works beside the first; a third does not come before one is withdrawn.
        var second = await Expect(await maker.PostAsJsonAsync($"{one}/keys", new { validDays = 30 }, Ct), 201);
        await Expect(await maker.PostAsJsonAsync($"{one}/keys", new { validDays = 30 }, Ct), 422, "iam.app_too_many_keys");
        var keys = second.GetProperty("app").GetProperty("keys").EnumerateArray().ToList();
        Assert.Equal(2, keys.Count);
        Assert.NotEqual(JsonValueKind.Null, keys[1].GetProperty("lastUsedAt").ValueKind);
        Assert.DoesNotContain(key, second.GetProperty("app").GetRawText());
        await Expect(await maker.PostAsJsonAsync($"{one}/keys/{keys[1].GetProperty("id")}/revoke", new { }, Ct), 200);
        await Expect(await With("X-Api-Key", key).GetAsync("/api/v1/ledger/accounts", Ct), 401, "iam.app_key_invalid");
        shop = With("X-Api-Key", second.GetProperty("key").GetString()!);
        await Expect(await shop.GetAsync("/api/v1/ledger/accounts", Ct), 200);

        // Switched off and on, addresses (the test server has none), then a limit of one a minute.
        await Expect(await maker.PostAsJsonAsync($"{one}/active", new { isActive = false }, Ct), 200);
        await Expect(await shop.GetAsync("/api/v1/ledger/accounts", Ct), 401, "iam.app_key_invalid");
        await Expect(await maker.PostAsJsonAsync($"{one}/active", new { isActive = true }, Ct), 200);
        await Expect(await maker.PutAsJsonAsync(one, new { name = "Web shop", requestsPerMinute = 100, allowedAddresses = new[] { "41.90.1.7", "10.0.0.0/8" } }, Ct), 200);
        await Expect(await shop.GetAsync("/api/v1/ledger/accounts", Ct), 403, "iam.app_address");
        await Expect(await maker.PutAsJsonAsync(one, new { name = "Web shop", requestsPerMinute = 1 }, Ct), 200);
        HttpResponseMessage over = null!;
        for (var i = 0; i < 3; i++) // a new minute may begin in between
        {
            over = await shop.GetAsync("/api/v1/ledger/accounts", Ct);
        }

        await Expect(over, 429, "iam.app_too_many");
        Assert.NotNull(over.Headers.RetryAfter);

        var events = (await Expect(await maker.GetAsync("/api/v1/iam/security-events", Ct), 200)).EnumerateArray()
            .Where(e => e.GetProperty("userName").GetString() == "app:shop").Select(e => e.GetProperty("kind").GetString()).ToHashSet();
        Assert.True(events.IsSupersetOf(["AppKeyCreated", "AppKeyRevoked", "AppRefused"]));

        Assert.True(await SqlRefused("UPDATE iam.app_keys SET expires_at = now() + interval '9 years'"));
        Assert.True(await SqlRefused("UPDATE iam.app_keys SET revoked_at = NULL WHERE revoked_at IS NOT NULL"));
        Assert.True(await SqlRefused("DELETE FROM iam.app_keys"));
        Assert.True(await SqlRefused("UPDATE iam.connected_apps SET role_id = (SELECT id FROM iam.roles WHERE code = 'ALL')"));
    }
}
