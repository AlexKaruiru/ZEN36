using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Security;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// Real sign-in on PostgreSQL (no dev shortcut): bootstrap the first administrator once, real tokens, roles and users with
/// maker-checker, first-login password change, permissions enforced (403), lockout and unlock, refresh-token rotation and
/// reuse detection, logout, security events and the SQL guards. Passwords here are throw-away test values.
/// </summary>
[Trait("Category", "Integration")]
public sealed class IdentityApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string AdminPassword = "Root-pass-2026x";
    private const string ClerkFirst = "First-pass-2026";
    private const string ClerkNew = "Second-pass-2027";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Anonymous() => fixture.Factory.CreateClient();

    private HttpClient Dev(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private HttpClient Bearer(string token)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> Expect(HttpResponseMessage response, HttpStatusCode status)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode} {response.StatusCode}: {text}");
        return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    private Task<HttpResponseMessage> Login(string user, string password) =>
        Anonymous().PostAsJsonAsync("/api/v1/iam/auth/login", new { userName = user, password }, Ct);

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
    public async Task Sign_in_roles_permissions_lockout_and_sessions()
    {
        // ---- First administrator, once.
        var wrongToken = await Anonymous().PostAsJsonAsync("/api/v1/iam/bootstrap", new
        {
            setupToken = "guess", userName = "admin", email = "admin@example.test", displayName = "Admin", password = AdminPassword,
        }, Ct);
        Assert.NotEqual(HttpStatusCode.OK, wrongToken.StatusCode);
        Assert.NotEqual(HttpStatusCode.Created, wrongToken.StatusCode);
        var boot = await Anonymous().PostAsJsonAsync("/api/v1/iam/bootstrap", new
        {
            setupToken = "integration-setup-token", userName = "admin", email = "admin@example.test", displayName = "Admin", password = AdminPassword,
        }, Ct);
        Assert.True(boot.IsSuccessStatusCode, await boot.Content.ReadAsStringAsync(Ct));
        var again = await Anonymous().PostAsJsonAsync("/api/v1/iam/bootstrap", new
        {
            setupToken = "integration-setup-token", userName = "admin2", email = "admin2@example.test", displayName = "Admin 2", password = AdminPassword,
        }, Ct);
        Assert.False(again.IsSuccessStatusCode); // closed once a user exists

        var adminTokens = await Expect(await Login("admin", AdminPassword), HttpStatusCode.OK);
        var admin = Bearer(adminTokens.GetProperty("accessToken").GetString()!);
        var me = await Expect(await admin.GetAsync("/api/v1/iam/me", Ct), HttpStatusCode.OK);
        Assert.Equal("admin", me.GetProperty("userName").GetString());

        // ---- What documents print about the client.
        var company = await Expect(await admin.GetAsync("/api/v1/iam/company", Ct), HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null, company.GetProperty("name").ValueKind); // not set up yet
        await Expect(await admin.PostAsJsonAsync("/api/v1/iam/org-units", new { code = "HQ", name = "Zen Traders Ltd", kind = "Company" }, Ct), HttpStatusCode.Created);
        var details = new { address = "12 Moi Avenue\nNairobi", taxPin = "P051234567A", logo = "data:image/png;base64,iVBORw0KGgo=" };
        await Expect(await admin.PutAsJsonAsync("/api/v1/iam/company", details, Ct), HttpStatusCode.OK);
        await Expect(await admin.PutAsJsonAsync("/api/v1/iam/company", new { address = "14 Moi Avenue", details.taxPin, details.logo, paymentDetails = "Paybill 123456", colour = "green" }, Ct), HttpStatusCode.OK);
        company = await Expect(await admin.GetAsync("/api/v1/iam/company", Ct), HttpStatusCode.OK);
        Assert.Equal("Zen Traders Ltd", company.GetProperty("name").GetString());
        Assert.Equal("14 Moi Avenue", company.GetProperty("address").GetString());
        Assert.Equal(details.logo, company.GetProperty("logo").GetString());
        Assert.Equal("Paybill 123456", company.GetProperty("paymentDetails").GetString());

        // The sign-in page shows whose system it is, and nothing else.
        using var visitor = Anonymous();
        var brand = await Expect(await visitor.GetAsync("/api/v1/iam/brand", Ct), HttpStatusCode.OK);
        Assert.Equal(["name=Zen Traders Ltd", $"logo={details.logo}", "colour=green"], brand.EnumerateObject().Select(p => $"{p.Name}={p.Value.GetString()}").ToList());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Bearer("not-a-token").GetAsync("/api/v1/iam/me", Ct)).StatusCode);

        // ---- A role that may only look at users, made by the admin and approved by someone else.
        var role = await Expect(await admin.PostAsJsonAsync("/api/v1/iam/roles", new { code = "VIEWER", name = "User viewer", permissions = new[] { "core.users.view" } }, Ct),
            HttpStatusCode.Created);
        var roleId = role.GetProperty("id").GetGuid();
        Assert.False((await admin.PostAsJsonAsync($"/api/v1/iam/roles/{roleId}/approve", new { remarks = "mine" }, Ct)).IsSuccessStatusCode);
        await Expect(await Dev("security.officer").PostAsJsonAsync($"/api/v1/iam/roles/{roleId}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);
        var badPermission = await admin.PostAsJsonAsync("/api/v1/iam/roles", new { code = "BAD", name = "Bad", permissions = new[] { "no.such.permission" } }, Ct);
        Assert.False(badPermission.IsSuccessStatusCode);

        var user = await Expect(await admin.PostAsJsonAsync("/api/v1/iam/users", new
        {
            userName = "clerk", email = "clerk@example.test", displayName = "Clerk", roleCodes = new[] { "VIEWER" }, initialPassword = ClerkFirst,
        }, Ct), HttpStatusCode.Created);
        var userId = user.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("clerk", ClerkFirst)).StatusCode); // not approved yet
        await Expect(await Dev("security.officer").PostAsJsonAsync($"/api/v1/iam/users/{userId}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

        // ---- Another administrator asks for a role change: that is the maker, not whoever added the user.
        Assert.Equal("admin", user.GetProperty("changedBy").GetString());
        Assert.Equal("admin", role.GetProperty("changedBy").GetString());
        var changed = await Expect(await Dev("second.admin").PostAsJsonAsync($"/api/v1/iam/users/{userId}/roles", new { roleCodes = new[] { "VIEWER" } }, Ct), HttpStatusCode.OK);
        Assert.Equal(("admin", "second.admin"), (changed.GetProperty("createdBy").GetString(), changed.GetProperty("changedBy").GetString()));
        Assert.False((await Dev("second.admin").PostAsJsonAsync($"/api/v1/iam/users/{userId}/approve", new { remarks = "mine" }, Ct)).IsSuccessStatusCode);
        await Expect(await Dev("security.officer").PostAsJsonAsync($"/api/v1/iam/users/{userId}/approve", new { remarks = "ok" }, Ct), HttpStatusCode.OK);

        // ---- First login must change the password; weak and reused passwords are refused.
        var first = await Expect(await Login("clerk", ClerkFirst), HttpStatusCode.OK);
        Assert.True(first.GetProperty("mustChangePassword").GetBoolean());
        var clerkFirst = Bearer(first.GetProperty("accessToken").GetString()!);
        Assert.False((await clerkFirst.PostAsJsonAsync("/api/v1/iam/auth/change-password", new { currentPassword = ClerkFirst, newPassword = "short1" }, Ct)).IsSuccessStatusCode);
        Assert.False((await clerkFirst.PostAsJsonAsync("/api/v1/iam/auth/change-password", new { currentPassword = ClerkFirst, newPassword = ClerkFirst }, Ct)).IsSuccessStatusCode);
        Assert.True((await clerkFirst.PostAsJsonAsync("/api/v1/iam/auth/change-password", new { currentPassword = ClerkFirst, newPassword = ClerkNew }, Ct)).IsSuccessStatusCode);

        var tokens = await Expect(await Login("clerk", ClerkNew), HttpStatusCode.OK);
        Assert.False(tokens.GetProperty("mustChangePassword").GetBoolean());
        var clerk = Bearer(tokens.GetProperty("accessToken").GetString()!);
        await Expect(await clerk.GetAsync("/api/v1/iam/users", Ct), HttpStatusCode.OK); // has core.users.view
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.PostAsJsonAsync("/api/v1/iam/users", new
        {
            userName = "sneaky", email = "s@example.test", displayName = "S", roleCodes = Array.Empty<string>(), initialPassword = ClerkFirst,
        }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.GetAsync("/api/v1/iam/roles", Ct)).StatusCode);
        foreach (var path in new[] { "/api/v1/ledger/accounts", "/api/v1/hr/employees", "/api/v1/inv/items", "/api/v1/fa/assets", "/api/v1/proc/purchase-orders",
                     "/api/v1/sales/sales-orders", "/api/v1/pos/tills", "/api/v1/crm/leads", "/api/v1/edms/documents", "/api/v1/legal/contracts" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await clerk.GetAsync(path, Ct)).StatusCode); // every module checks permissions, not just sign-in
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.PostAsJsonAsync("/api/v1/inv/stock-documents", new
        {
            kind = "Receipt", date = "2026-12-22", warehouseCode = "W1", toWarehouseCode = (string?)null, contraAccountCode = (string?)"2150",
            reference = (string?)null, notes = (string?)null, lines = Array.Empty<object>(),
        }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clerk.PutAsJsonAsync($"/api/v1/inv/stock-documents/{Guid.NewGuid()}", new
        {
            kind = "Receipt", date = "2026-12-22", warehouseCode = "W1", toWarehouseCode = (string?)null, contraAccountCode = (string?)"2150",
            reference = (string?)null, notes = (string?)null, lines = Array.Empty<object>(),
        }, Ct)).StatusCode);

        // ---- Refresh rotates; using the old refresh token again ends the whole session family.
        var oldRefresh = tokens.GetProperty("refreshToken").GetString()!;
        var rotated = await Expect(await Anonymous().PostAsJsonAsync("/api/v1/iam/auth/refresh", new { refreshToken = oldRefresh }, Ct), HttpStatusCode.OK);
        Assert.NotEqual(oldRefresh, rotated.GetProperty("refreshToken").GetString());
        Assert.False((await Anonymous().PostAsJsonAsync("/api/v1/iam/auth/refresh", new { refreshToken = oldRefresh }, Ct)).IsSuccessStatusCode);
        Assert.False((await Anonymous().PostAsJsonAsync("/api/v1/iam/auth/refresh", new { refreshToken = rotated.GetProperty("refreshToken").GetString() }, Ct)).IsSuccessStatusCode);

        // ---- Three wrong passwords lock the account; the right one then fails until an admin unlocks it.
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login("clerk", "Wrong-password-1")).StatusCode);
        }

        Assert.False((await Login("clerk", ClerkNew)).IsSuccessStatusCode);
        Assert.True((await Expect(await admin.GetAsync($"/api/v1/iam/users/{userId}", Ct), HttpStatusCode.OK)).GetProperty("isLocked").GetBoolean());
        await Expect(await admin.PostAsync($"/api/v1/iam/users/{userId}/unlock", null, Ct), HttpStatusCode.OK);
        var back = await Expect(await Login("clerk", ClerkNew), HttpStatusCode.OK);

        // ---- Logout ends that session's refresh token.
        await Anonymous().PostAsJsonAsync("/api/v1/iam/auth/logout", new { refreshToken = back.GetProperty("refreshToken").GetString() }, Ct);
        Assert.False((await Anonymous().PostAsJsonAsync("/api/v1/iam/auth/refresh", new { refreshToken = back.GetProperty("refreshToken").GetString() }, Ct)).IsSuccessStatusCode);

        var events = await Expect(await admin.GetAsync("/api/v1/iam/security-events", Ct), HttpStatusCode.OK);
        var kinds = events.EnumerateArray().Select(e => e.GetProperty("kind").GetString()).ToHashSet();
        foreach (var kind in new[] { "Bootstrap", "LoginSucceeded", "LoginFailed", "LockedOut", "Unlocked", "PasswordChanged", "RefreshReuseDetected" })
        {
            Assert.Contains(kind, kinds);
        }

        var hour = DateTimeOffset.UtcNow.AddHours(1).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(events.GetArrayLength(), (await Expect(await admin.GetAsync($"/api/v1/iam/security-events?to={hour}", Ct), HttpStatusCode.OK)).GetArrayLength());
        Assert.Equal(0, (await Expect(await admin.GetAsync($"/api/v1/iam/security-events?from={hour}", Ct), HttpStatusCode.OK)).GetArrayLength());

        // ---- The database keeps identities and their history.
        Assert.True(await SqlRefused("UPDATE iam.users SET user_name = 'boss' WHERE user_name = 'clerk'"));
        Assert.True(await SqlRefused("DELETE FROM iam.users WHERE user_name = 'clerk'"));
        Assert.True(await SqlRefused("UPDATE iam.roles SET code = 'ROOT' WHERE code = 'VIEWER'"));
        Assert.True(await SqlRefused("UPDATE iam.security_events SET detail = 'nothing'"));
        Assert.True(await SqlRefused("DELETE FROM iam.security_events"));
        Assert.True(await SqlRefused("DELETE FROM iam.password_history"));
        Assert.True(await SqlRefused("UPDATE iam.refresh_tokens SET revoked_at = NULL"));
    }
}
