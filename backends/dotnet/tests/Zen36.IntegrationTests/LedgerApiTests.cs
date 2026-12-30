using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// A fresh PostgreSQL database per test class: a throw-away database on the local server when ZEN36_TEST_DB (or
/// appsettings.Test.local.json, git-ignored) gives a connection string, else a Docker container (Testcontainers).
/// The local login needs CREATEDB; the database it names is only used to create and drop the throw-away ones.
/// </summary>
public sealed class PostgresApiFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _postgres;
    private string? _localServer;
    private string? _localDatabase;

    /// <summary>The default ones and "clients", which only our own office has.</summary>
    private static readonly string[] EveryModule =
        ["fin", "fa", "inv", "proc", "sales", "hr", "edms", "legal", "crm", "pos", "rpt", "edu", "tax", "hms", "prj", "bnk", "desk", "clients"];

    /// <summary>Throw-away EDMS file store for this class, deleted afterwards.</summary>
    public string FilesPath { get; } = Path.Combine(Path.GetTempPath(), $"zen36-edms-{Guid.NewGuid():N}");

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        string connection;
        _localServer = LocalTestDatabase.ConnectionString();
        if (_localServer is not null)
        {
            var b = new NpgsqlConnectionStringBuilder(_localServer);
            _localDatabase = $"{b.Database}_{Guid.NewGuid():N}"[..Math.Min(63, (b.Database?.Length ?? 0) + 33)];
            await using (var admin = new NpgsqlConnection(_localServer))
            {
                await admin.OpenAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{_localDatabase}\"", admin);
                await create.ExecuteNonQueryAsync();
            }

            b.Database = _localDatabase;
            connection = b.ConnectionString;
        }
        else
        {
            _postgres = new PostgreSqlBuilder("postgres:18").Build();
            await _postgres.StartAsync();
            connection = _postgres.GetConnectionString();
        }

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.UseSetting("ConnectionStrings:Zen36", connection);
            foreach (var (code, i) in EveryModule.Select((c, i) => (c, i)))
            {
                b.UseSetting($"Licensing:EnabledModules:{i}", code);
            }

            b.UseSetting("Database:MigrateOnStartup", "true");
            b.UseSetting("Procurement:GoodsReceivedNotInvoicedAccountCode", "2150"); // used by the sales and procurement tests
            b.UseSetting("Ledger:RetainedEarningsAccountCode", "3100");
            b.UseSetting("Ledger:RealizedFxAccountCode", "7000");
            b.UseSetting("Sales:CostOfSalesAccountCode", "5100");
            b.UseSetting("Sales:OverdueDaysAllowed", "3650"); // the stories have fixed dates
            b.UseSetting("Hr:SalariesExpenseAccountCode", "6000");
            b.UseSetting("Hr:NetPayAccountCode", "2300");
            b.UseSetting("Iam:BootstrapToken", "integration-setup-token");
            b.UseSetting("Legal:FeesExpenseAccountCode", "6300");
            b.UseSetting("Pos:RevenueAccountCode", "4500");
            b.UseSetting("Pos:CostOfSalesAccountCode", "5100");
            b.UseSetting("Pos:CashOverShortAccountCode", "5800");
            b.UseSetting("Education:CurrencyCode", "KES");
            b.UseSetting("Education:ReceivableAccountCode", "1100");
            b.UseSetting("Healthcare:CurrencyCode", "KES");
            b.UseSetting("Healthcare:ReceivableAccountCode", "1100");
            b.UseSetting("Healthcare:PharmacyWarehouseCode", "PHARM");
            b.UseSetting("Healthcare:DrugCostAccountCode", "5100");
            b.UseSetting("Banking:DefaultCoreBranch", "001");
            b.UseSetting("Banking:Gateway:Mode", "Simulate");
            b.UseSetting("Edms:StoragePath", FilesPath);
            b.UseSetting("Desk:StoragePath", Path.Combine(FilesPath, "tickets"));
            b.UseSetting("Hr:StoragePath", Path.Combine(FilesPath, "staff"));
            b.UseSetting("Mail:PickupFolder", Path.Combine(FilesPath, "mail"));
            // Never the real mail account of this PC (appsettings.Development.local.json).
            b.UseSetting("Mail:OnlyTo", string.Empty);
            b.UseSetting("Mail:Host", string.Empty);
            b.UseSetting("Mail:User", string.Empty);
            b.UseSetting("Mail:Password", string.Empty);
        });
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        if (Directory.Exists(FilesPath))
        {
            Directory.Delete(FilesPath, recursive: true);
        }
        if (_postgres is not null)
        {
            await _postgres.DisposeAsync();
        }

        if (_localServer is not null && _localDatabase is not null)
        {
            NpgsqlConnection.ClearAllPools();
            await using var admin = new NpgsqlConnection(_localServer);
            await admin.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_localDatabase}\" WITH (FORCE)", admin) { CommandTimeout = 180 }; // slow when other suites run beside it
            await drop.ExecuteNonQueryAsync();
        }
    }
}

internal static class LocalTestDatabase
{
    /// <summary>ZEN36_TEST_DB, else ConnectionStrings:Zen36Test in appsettings.Test.local.json next to the test assembly; null = use Docker.</summary>
    public static string? ConnectionString()
    {
        var env = Environment.GetEnvironmentVariable("ZEN36_TEST_DB");
        if (!string.IsNullOrWhiteSpace(env))
        {
            return env;
        }

        var file = Path.Combine(AppContext.BaseDirectory, "appsettings.Test.local.json");
        if (!File.Exists(file))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        return doc.RootElement.TryGetProperty("ConnectionStrings", out var cs) && cs.TryGetProperty("Zen36Test", out var v) && v.GetString() is { Length: > 0 } s ? s : null;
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
    public async Task Journals_are_listed_newest_first_filtered_and_in_parts()
    {
        var client = fixture.Factory.CreateClient();
        var bank = await CreateAccount(client, "1300", "Asset");
        var fees = await CreateAccount(client, "4300", "Income");
        var other = await CreateAccount(client, "4301", "Income");
        var numbers = new List<long>();
        foreach (var (date, text, income) in new[] { ("2025-01-10", "List test 100% paid", fees), ("2025-01-20", "List test second", fees), ("2025-02-05", "List test third", other) })
        {
            var posted = await client.PostAsJsonAsync("/api/v1/ledger/journals", new
            {
                entryDate = date,
                reference = "LT-" + date,
                description = text,
                lines = new object[] { new { accountId = bank, debit = 7m, credit = 0m }, new { accountId = bank, debit = 3m, credit = 0m }, new { accountId = income, debit = 0m, credit = 10m } },
            }, Ct);
            numbers.Add((await posted.Content.ReadFromJsonAsync<JsonElement>(Json, Ct)).GetProperty("number").GetInt64());
        }

        async Task<long[]> List(string query) =>
            (await client.GetFromJsonAsync<JsonElement>($"/api/v1/ledger/journals?{query}", Json, Ct)).EnumerateArray().Select(j => j.GetProperty("number").GetInt64()).ToArray();

        Assert.Equal([numbers[2], numbers[1], numbers[0]], await List($"accountId={bank}"));
        Assert.Equal([numbers[1], numbers[0]], await List($"accountId={fees}"));
        Assert.Equal([numbers[1]], await List("from=2025-01-11&to=2025-01-31"));
        Assert.Equal([numbers[2], numbers[1]], await List($"accountId={bank}&take=2"));
        Assert.Equal([numbers[0]], await List($"accountId={bank}&take=2&before={numbers[1]}"));
        Assert.Equal([numbers[1]], await List("search=TEST%20SECOND"));
        Assert.Equal([numbers[2]], await List("search=lt-2025-02"));
        Assert.Equal([numbers[0]], await List("search=100%25")); // a % typed by the user is not a wildcard
        Assert.Contains(numbers[0], await List($"search={numbers[0]}"));

        var first = (await client.GetFromJsonAsync<JsonElement>($"/api/v1/ledger/journals?accountId={other}", Json, Ct))[0];
        Assert.Equal(10m, first.GetProperty("total").GetDecimal());
        Assert.Equal("fin", first.GetProperty("sourceModule").GetString());
        Assert.Equal("dev.user", first.GetProperty("postedBy").GetString());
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
