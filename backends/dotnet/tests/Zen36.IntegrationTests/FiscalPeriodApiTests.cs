using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

[Trait("Category", "Integration")]
public sealed class FiscalPeriodApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonElement> Body(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Json, Ct);

    private static async Task<Guid> CreateAccount(HttpClient client, string code, string type)
    {
        var response = await client.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Body(response)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> PostJournal(HttpClient client, string date, Guid debit, Guid credit) =>
        client.PostAsJsonAsync("/api/v1/ledger/journals", new
        {
            entryDate = date,
            description = "Period test",
            lines = new object[] { new { accountId = debit, debit = 10m, credit = 0m }, new { accountId = credit, debit = 0m, credit = 10m } },
        }, Ct);

    [Fact]
    public async Task Closed_period_refuses_journals_until_reopened()
    {
        var client = fixture.Factory.CreateClient();
        var cash = await CreateAccount(client, "1900", "Asset");
        var sales = await CreateAccount(client, "4900", "Income");

        var created = await client.PostAsJsonAsync("/api/v1/ledger/periods", new { code = "2030-01", startDate = "2030-01-01", endDate = "2030-01-31" }, Ct);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var periodId = (await Body(created)).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.Created, (await PostJournal(client, "2030-01-10", cash, sales)).StatusCode);

        var closed = await client.PostAsync($"/api/v1/ledger/periods/{periodId}/close", null, Ct);
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal("Closed", (await Body(closed)).GetProperty("status").GetString());

        var refused = await PostJournal(client, "2030-01-31", cash, sales);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        Assert.Equal("ledger.period_closed", (await Body(refused)).GetProperty("code").GetString());

        Assert.Equal(HttpStatusCode.Created, (await PostJournal(client, "2030-02-01", cash, sales)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/v1/ledger/periods/{periodId}/close", null, Ct)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/ledger/periods/{periodId}/reopen", null, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostJournal(client, "2030-01-31", cash, sales)).StatusCode);
    }

    [Fact]
    public async Task Overlapping_period_returns_409()
    {
        var client = fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync("/api/v1/ledger/periods", new { code = "2031-03", startDate = "2031-03-01", endDate = "2031-03-31" }, Ct)).StatusCode);

        var overlap = await client.PostAsJsonAsync("/api/v1/ledger/periods", new { code = "2031-Q1", startDate = "2031-01-01", endDate = "2031-03-01" }, Ct);

        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
        Assert.Equal("ledger.period_overlaps", (await Body(overlap)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Database_refuses_a_journal_in_a_closed_period_even_without_the_app()
    {
        var client = fixture.Factory.CreateClient();
        var created = await client.PostAsJsonAsync("/api/v1/ledger/periods", new { code = "2032-05", startDate = "2032-05-01", endDate = "2032-05-31" }, Ct);
        var periodId = (await Body(created)).GetProperty("id").GetGuid();
        await client.PostAsync($"/api/v1/ledger/periods/{periodId}/close", null, Ct);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();

        var error = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO ledger.journal_entries (id, number, entry_date, description, status, source_module, created_by, created_at)
            VALUES (gen_random_uuid(), 999999, DATE '2032-05-10', 'bypass', 'Posted', 'fin', 'test', now())
            """,
            Ct));
        Assert.Contains("closed period", error.Message, StringComparison.Ordinal);
    }
}
