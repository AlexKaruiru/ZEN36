using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

public sealed class PostgresApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18").Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        await _postgres.StartAsync();
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:Zen36", _postgres.GetConnectionString());
            b.UseSetting("Database:MigrateOnStartup", "true");
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

[Trait("Category", "Integration")]
public sealed class LedgerApiTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> CreateAccount(HttpClient client, string code, string type)
    {
        var response = await client.PostAsJsonAsync("/api/v1/ledger/accounts", new { code, name = $"Account {code}", type }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Json, Ct)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Post_balanced_journal_then_reverse_it()
    {
        var client = fixture.Factory.CreateClient();
        var cash = await CreateAccount(client, "1000", "Asset");
        var sales = await CreateAccount(client, "4000", "Income");

        var posted = await client.PostAsJsonAsync("/api/v1/ledger/journals", new
        {
            entryDate = "2026-12-15",
            description = "Cash sale",
            lines = new object[] { new { accountId = cash, debit = 150.25m, credit = 0m }, new { accountId = sales, debit = 0m, credit = 150.25m } },
        }, Ct);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var journalId = (await posted.Content.ReadFromJsonAsync<JsonElement>(Json, Ct)).GetProperty("id").GetGuid();

        var reversed = await client.PostAsJsonAsync($"/api/v1/ledger/journals/{journalId}/reverse", new { entryDate = "2026-12-16" }, Ct);
        Assert.Equal(HttpStatusCode.Created, reversed.StatusCode);

        var again = await client.PostAsJsonAsync($"/api/v1/ledger/journals/{journalId}/reverse", new { entryDate = "2026-12-16" }, Ct);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Unbalanced_journal_returns_422_with_code()
    {
        var client = fixture.Factory.CreateClient();
        var a = await CreateAccount(client, "1100", "Asset");
        var b = await CreateAccount(client, "4100", "Income");

        var response = await client.PostAsJsonAsync("/api/v1/ledger/journals", new
        {
            entryDate = "2026-12-15",
            description = "Bad",
            lines = new object[] { new { accountId = a, debit = 10m, credit = 0m }, new { accountId = b, debit = 0m, credit = 9m } },
        }, Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Json, Ct);
        Assert.Equal("ledger.journal_unbalanced", problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Creating_an_account_is_stamped_and_logged()
    {
        var client = fixture.Factory.CreateClient();
        var id = await CreateAccount(client, "2000", "Liability");

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        var account = await db.Accounts.SingleAsync(x => x.Id == id, Ct);
        Assert.Equal("dev.user", account.CreatedBy);
        Assert.True(await db.AuditLog.AnyAsync(x => x.EntityId == id, Ct));
    }

    [Fact]
    public async Task Database_refuses_to_edit_posted_lines()
    {
        var client = fixture.Factory.CreateClient();
        var a = await CreateAccount(client, "1200", "Asset");
        var b = await CreateAccount(client, "4200", "Income");
        await client.PostAsJsonAsync("/api/v1/ledger/journals", new
        {
            entryDate = "2026-12-15",
            description = "Guard test",
            lines = new object[] { new { accountId = a, debit = 5m, credit = 0m }, new { accountId = b, debit = 0m, credit = 5m } },
        }, Ct);

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync("UPDATE ledger.journal_lines SET debit = debit + 1", Ct));
    }

    [Fact]
    public async Task Licensed_modules_are_listed()
    {
        var modules = await fixture.Factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/v1/system/modules", Json, Ct);
        Assert.Contains(modules.EnumerateArray(), m => m.GetProperty("code").GetString() == "fin");
    }
}
