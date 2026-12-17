using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zen36.Infrastructure.Common.Security;

namespace Zen36.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class PostingRuleApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private const string Rules = "/api/v1/ledger/posting-rules";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Json, Ct);

    /// <summary>A client acting as another user (Development-only X-Dev-User header).</summary>
    private HttpClient As(string user)
    {
        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Add(HttpCurrentUser.DevUserHeader, user);
        return client;
    }

    private static async Task CreateAccount(HttpClient client, string code, string type)
    {
        var response = await client.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static Task<HttpResponseMessage> CreateRule(HttpClient client, string code) =>
        client.PostAsJsonAsync(Rules, new
        {
            code,
            description = "Sales invoice",
            lines = new object[]
            {
                new { side = "Debit", accountCode = "1910", amountKey = "gross" },
                new { side = "Credit", accountCode = "4910", amountKey = "net" },
                new { side = "Credit", accountCode = "2910", amountKey = "tax" },
            },
        }, Ct);

    private static Task<HttpResponseMessage> PostByRule(HttpClient client, string rule) =>
        client.PostAsJsonAsync("/api/v1/ledger/journals/by-rule", new
        {
            ruleCode = rule,
            entryDate = "2031-03-10",
            reference = "INV-1",
            description = "Invoice INV-1",
            amounts = new Dictionary<string, decimal> { ["gross"] = 116m, ["net"] = 100m, ["tax"] = 16m },
        }, Ct);

    private async Task EnsureAccounts(HttpClient maker)
    {
        var list = await Body(await maker.GetAsync("/api/v1/ledger/accounts", Ct));
        var existing = list.EnumerateArray().Select(a => a.GetProperty("code").GetString()).ToHashSet();
        foreach (var (code, type) in new[] { ("1910", "Asset"), ("4910", "Income"), ("2910", "Liability") })
        {
            if (!existing.Contains(code))
            {
                await CreateAccount(maker, code, type);
            }
        }
    }

    [Fact]
    public async Task Rule_posts_only_after_another_user_approves_it()
    {
        var maker = As("maker.one");
        await EnsureAccounts(maker);

        var created = await CreateRule(maker, "it.sales.invoice");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Pending", (await Body(created)).GetProperty("status").GetString());

        var early = await PostByRule(maker, "it.sales.invoice");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, early.StatusCode);
        Assert.Equal("ledger.rule_not_approved", (await Body(early)).GetProperty("code").GetString());

        var own = await maker.PostAsync($"{Rules}/it.sales.invoice/approve", null, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, own.StatusCode);
        Assert.Equal("audit.maker_cannot_check", (await Body(own)).GetProperty("code").GetString());

        var approved = await As("checker.one").PostAsJsonAsync($"{Rules}/it.sales.invoice/approve", new { remarks = "ok" }, Ct);
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal("Approved", (await Body(approved)).GetProperty("status").GetString());

        var posted = await PostByRule(maker, "it.sales.invoice");
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var journal = await Body(posted);
        Assert.Equal(116m, journal.GetProperty("totalDebit").GetDecimal());
        Assert.Equal(116m, journal.GetProperty("totalCredit").GetDecimal());
        Assert.Equal(["1910", "4910", "2910"], journal.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("accountCode").GetString()));
    }

    [Fact]
    public async Task Put_replaces_lines_and_sends_rule_back_to_pending()
    {
        var maker = As("maker.two");
        await EnsureAccounts(maker);
        Assert.Equal(HttpStatusCode.Created, (await CreateRule(maker, "it.cash.sale")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await As("checker.two").PostAsync($"{Rules}/it.cash.sale/approve", null, Ct)).StatusCode);

        // Two lines where there were three, with line 1 changing account: old rows must go before new ones go in
        // (unique (posting_rule_id, line_no)).
        var updated = await maker.PutAsJsonAsync($"{Rules}/it.cash.sale", new
        {
            description = "Cash sale",
            lines = new object[]
            {
                new { side = "Debit", accountCode = "2910", amountKey = "amount" },
                new { side = "Credit", accountCode = "4910", amountKey = "amount" },
            },
        }, Ct);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var rule = await Body(await maker.GetAsync($"{Rules}/it.cash.sale", Ct));
        Assert.Equal("Pending", rule.GetProperty("status").GetString());
        Assert.Equal("Cash sale", rule.GetProperty("description").GetString());
        Assert.Equal(
            [(1, "2910"), (2, "4910")],
            rule.GetProperty("lines").EnumerateArray().Select(l => (l.GetProperty("lineNo").GetInt32(), l.GetProperty("accountCode").GetString())));
    }

    [Fact]
    public async Task Rule_with_unknown_account_or_taken_code_is_refused()
    {
        var maker = As("maker.three");
        var unknown = await maker.PostAsJsonAsync(Rules, new
        {
            code = "it.bad.account",
            description = "Bad",
            lines = new object[]
            {
                new { side = "Debit", accountCode = "NOPE", amountKey = "amount" },
                new { side = "Credit", accountCode = "NOPE2", amountKey = "amount" },
            },
        }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);

        await EnsureAccounts(maker);
        Assert.Equal(HttpStatusCode.Created, (await CreateRule(maker, "it.dupe")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CreateRule(maker, "IT.DUPE")).StatusCode);
    }
}
