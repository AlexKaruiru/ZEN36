using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using Zen36.Infrastructure.Common.Security;

namespace Zen36.IntegrationTests;

/// <summary>
/// Whoever edits a pending record last is its maker, also when only child rows change (a role's permissions, a user's
/// roles, a rule's or budget's lines): they cannot approve it, and the first maker then can.
/// </summary>
[Trait("Category", "Integration")]
public sealed class MakerCheckerApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<JsonElement> Send(string user, HttpMethod method, string path, object? body, HttpStatusCode expected)
    {
        using var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        using var request = new HttpRequestMessage(method, "/api/v1/" + path) { Content = body is null ? null : JsonContent.Create(body) };
        var response = await client.SendAsync(request, Ct);
        var text = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expected, $"{user} {method} {path}: {(int)response.StatusCode} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    /// <summary>Bob edited last: his approval is refused, Alice's is taken.</summary>
    private async Task BobCannotApproveAliceCan(string record)
    {
        var refused = await Send("bob", HttpMethod.Post, record + "/approve", new { remarks = "own edit" }, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("audit.maker_cannot_check", refused.GetProperty("code").GetString());
        var approved = await Send("alice", HttpMethod.Post, record + "/approve", new { remarks = "ok" }, HttpStatusCode.OK);
        Assert.Equal("Approved", approved.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Editing_only_child_rows_makes_the_editor_the_maker()
    {
        var role = await Send("alice", HttpMethod.Post, "iam/roles", new { code = "MC1", name = "Role", permissions = new[] { "core.users.view" } }, HttpStatusCode.Created);
        var rolePath = $"iam/roles/{role.GetProperty("id").GetGuid()}";
        await Send("bob", HttpMethod.Post, rolePath + "/permissions", new { permissions = new[] { "*" } }, HttpStatusCode.OK);
        await BobCannotApproveAliceCan(rolePath);

        var second = await Send("alice", HttpMethod.Post, "iam/roles", new { code = "MC2", name = "Role 2", permissions = new[] { "core.org.view" } }, HttpStatusCode.Created);
        await Send("bob", HttpMethod.Post, $"iam/roles/{second.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, HttpStatusCode.OK);
        var user = await Send("alice", HttpMethod.Post, "iam/users", new
        {
            userName = "mc.user", email = "mc@example.test", displayName = "MC", roleCodes = new[] { "MC2" }, initialPassword = "First-pass-2026",
        }, HttpStatusCode.Created);
        var userPath = $"iam/users/{user.GetProperty("id").GetGuid()}";
        await Send("bob", HttpMethod.Post, userPath + "/roles", new { roleCodes = new[] { "MC1" } }, HttpStatusCode.OK);
        await BobCannotApproveAliceCan(userPath);

        foreach (var (code, type) in new[] { ("1010", "Asset"), ("4000", "Income"), ("5000", "Expense") })
        {
            await Send("alice", HttpMethod.Post, "ledger/accounts", new { code, name = code, type }, HttpStatusCode.Created);
        }

        object[] Lines(string debit) => [new { side = "Debit", accountCode = debit, amountKey = "amount" }, new { side = "Credit", accountCode = "4000", amountKey = "amount" }];
        await Send("alice", HttpMethod.Post, "ledger/posting-rules", new { code = "mc.rule", description = "Rule", lines = Lines("1010") }, HttpStatusCode.Created);
        await Send("bob", HttpMethod.Put, "ledger/posting-rules/mc.rule", new { description = "Rule", lines = Lines("5000") }, HttpStatusCode.OK);
        await BobCannotApproveAliceCan("ledger/posting-rules/mc.rule");

        object[] Budget(decimal total) => [new { accountCode = "5000", total }];
        await Send("alice", HttpMethod.Post, "ledger/budgets", new { code = "MC27", name = "Budget", startMonth = "2027-01-01", months = 12, lines = Budget(1200m) }, HttpStatusCode.Created);
        await Send("bob", HttpMethod.Put, "ledger/budgets/MC27", new { name = "Budget", lines = Budget(999_999m) }, HttpStatusCode.OK);
        await BobCannotApproveAliceCan("ledger/budgets/MC27");
    }

    /// <summary>Another person disabling the user must not free whoever proposed the roles to approve them.</summary>
    [Fact]
    public async Task Another_change_in_between_does_not_let_the_maker_approve()
    {
        var role = await Send("alice", HttpMethod.Post, "iam/roles", new { code = "MC3", name = "Role 3", permissions = new[] { "core.org.view" } }, HttpStatusCode.Created);
        await Send("bob", HttpMethod.Post, $"iam/roles/{role.GetProperty("id").GetGuid()}/approve", new { remarks = "ok" }, HttpStatusCode.OK);
        var user = await Send("alice", HttpMethod.Post, "iam/users", new
        {
            userName = "mc.between", email = "between@example.test", displayName = "MC", roleCodes = new[] { "MC3" }, initialPassword = "First-pass-2026",
        }, HttpStatusCode.Created);
        var path = $"iam/users/{user.GetProperty("id").GetGuid()}";

        await Send("bob", HttpMethod.Post, path + "/disable", null, HttpStatusCode.OK);
        await Send("bob", HttpMethod.Post, path + "/enable", null, HttpStatusCode.OK);
        var events = await Send("bob", HttpMethod.Get, $"iam/security-events?userId={user.GetProperty("id").GetGuid()}", null, HttpStatusCode.OK);
        Assert.Equal("Enabled", events[0].GetProperty("kind").GetString());
        foreach (var name in new[] { "alice", "bob" })
        {
            var refused = await Send(name, HttpMethod.Post, path + "/approve", new { remarks = "mine" }, HttpStatusCode.UnprocessableEntity);
            Assert.Equal("audit.maker_cannot_check", refused.GetProperty("code").GetString());
        }

        var approved = await Send("carol", HttpMethod.Post, path + "/approve", new { remarks = "ok" }, HttpStatusCode.OK);
        Assert.Equal("Approved", approved.GetProperty("status").GetString());
        Assert.Equal("alice", approved.GetProperty("changedBy").GetString());
        Assert.Equal("carol", approved.GetProperty("verifiedBy").GetString());
    }
}
