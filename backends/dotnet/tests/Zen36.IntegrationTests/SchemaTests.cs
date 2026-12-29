using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Crm.Infrastructure;
using Zen36.Modules.Clients.Infrastructure;
using Zen36.Modules.Desk.Infrastructure;
using Zen36.Modules.Edms.Infrastructure;
using Zen36.Modules.FixedAssets.Infrastructure;
using Zen36.Modules.Hr.Infrastructure;
using Zen36.Modules.Identity.Infrastructure;
using Zen36.Modules.Inventory.Infrastructure;
using Zen36.Modules.Ledger.Infrastructure;
using Zen36.Modules.Legal.Infrastructure;
using Zen36.Modules.Pos.Infrastructure;
using Zen36.Modules.Education.Infrastructure;
using Zen36.Modules.Tax.Infrastructure;
using Zen36.Modules.Healthcare.Infrastructure;
using Zen36.Modules.Projects.Infrastructure;
using Zen36.Modules.Banking.Infrastructure;
using Zen36.Modules.Reporting.Infrastructure;
using Zen36.Modules.Procurement.Infrastructure;
using Zen36.Modules.Sales.Infrastructure;

namespace Zen36.IntegrationTests;

/// <summary>
/// The SQL migrations are the source of truth; EF only maps them. These tests fail if the two drift apart,
/// or if the runner misbehaves.
/// </summary>
[Trait("Category", "Integration")]
public sealed class SchemaTests(PostgresApiFixture fixture) : IClassFixture<PostgresApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ledger_schema_matches_the_EF_model() => await AssertSchemaMatches<LedgerDbContext>();

    [Fact]
    public async Task FixedAssets_schema_matches_the_EF_model() => await AssertSchemaMatches<FixedAssetsDbContext>();

    [Fact]
    public async Task Inventory_schema_matches_the_EF_model() => await AssertSchemaMatches<InventoryDbContext>();

    [Fact]
    public async Task Procurement_schema_matches_the_EF_model() => await AssertSchemaMatches<ProcurementDbContext>();

    [Fact]
    public async Task Sales_schema_matches_the_EF_model() => await AssertSchemaMatches<SalesDbContext>();

    [Fact]
    public async Task Hr_schema_matches_the_EF_model() => await AssertSchemaMatches<HrDbContext>();

    [Fact]
    public async Task Edms_schema_matches_the_EF_model() => await AssertSchemaMatches<EdmsDbContext>();

    [Fact]
    public async Task Legal_schema_matches_the_EF_model() => await AssertSchemaMatches<LegalDbContext>();

    [Fact]
    public async Task Crm_schema_matches_the_EF_model() => await AssertSchemaMatches<CrmDbContext>();

    [Fact]
    public async Task Pos_schema_matches_the_EF_model() => await AssertSchemaMatches<PosDbContext>();

    [Fact]
    public async Task Reporting_schema_matches_the_EF_model() => await AssertSchemaMatches<ReportingDbContext>();

    [Fact]
    public async Task Education_schema_matches_the_EF_model() => await AssertSchemaMatches<EducationDbContext>();

    [Fact]
    public async Task Tax_schema_matches_the_EF_model() => await AssertSchemaMatches<TaxDbContext>();

    [Fact]
    public async Task Healthcare_schema_matches_the_EF_model() => await AssertSchemaMatches<HealthcareDbContext>();

    [Fact]
    public async Task Projects_schema_matches_the_EF_model() => await AssertSchemaMatches<ProjectsDbContext>();

    [Fact]
    public async Task Banking_schema_matches_the_EF_model() => await AssertSchemaMatches<BankingDbContext>();

    [Fact]
    public async Task Desk_schema_matches_the_EF_model() => await AssertSchemaMatches<DeskDbContext>();

    [Fact]
    public async Task Clients_schema_matches_the_EF_model() => await AssertSchemaMatches<ClientsDbContext>();

    [Fact]
    public async Task Identity_schema_matches_the_EF_model() => await AssertSchemaMatches<IdentityDbContext>();

    [Fact]
    public async Task Running_migrations_again_changes_nothing()
    {
        _ = fixture.Factory.Services; // host started, migrations applied once
        using var scope = fixture.Factory.Services.CreateScope();
        await scope.ServiceProvider.RunSqlMigrationsAsync(typeof(LedgerDbContext).Assembly, LedgerDbContext.SchemaName, Ct);

        var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
        var applied = await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM ledger.schema_migrations").ToListAsync(Ct);
        var files = SqlMigrationSource.FromAssembly(typeof(LedgerDbContext).Assembly, LedgerDbContext.SchemaName).Count;
        Assert.Equal(files, applied.Single());
    }

    [Fact]
    public async Task Edited_migration_is_refused()
    {
        _ = fixture.Factory.Services;
        using var scope = fixture.Factory.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.GetConnectionString()!;
        var edited = SqlMigrationSource.FromAssembly(typeof(LedgerDbContext).Assembly, LedgerDbContext.SchemaName)
            .Select(m => m.Version == 1 ? new SqlMigration(1, m.Name, m.Sql + "\n-- edited") : m)
            .ToList();

        var migrator = scope.ServiceProvider.GetRequiredService<SqlMigrator>();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => migrator.MigrateAsync(connection, LedgerDbContext.SchemaName, edited, Ct));
        Assert.Contains("changed after it was applied", error.Message, StringComparison.Ordinal);
    }

    private async Task AssertSchemaMatches<TContext>()
        where TContext : DbContext
    {
        _ = fixture.Factory.Services;
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();

        var expected = new Dictionary<string, (bool Nullable, int? MaxLength)>();
        foreach (var entity in db.Model.GetEntityTypes())
        {
            var table = entity.GetTableName()!;
            var schema = entity.GetSchema() ?? db.Model.GetDefaultSchema()!;
            var store = StoreObjectIdentifier.Table(table, schema);
            foreach (var property in entity.GetProperties())
            {
                expected[$"{schema}.{table}.{property.GetColumnName(store)}"] = (property.IsColumnNullable(store), property.GetMaxLength());
            }
        }

        var schemas = expected.Keys.Select(k => k.Split('.')[0]).Distinct().ToArray();
        var actual = new Dictionary<string, (bool Nullable, int? MaxLength)>();
        await using (var conn = new NpgsqlConnection(db.Database.GetConnectionString()))
        {
            await conn.OpenAsync(Ct);
            await using var cmd = new NpgsqlCommand(
                """
                SELECT table_schema, table_name, column_name, is_nullable = 'YES', character_maximum_length
                  FROM information_schema.columns
                 WHERE table_schema = ANY(@schemas) AND table_name <> 'schema_migrations'
                """,
                conn);
            cmd.Parameters.AddWithValue("schemas", schemas);
            await using var reader = await cmd.ExecuteReaderAsync(Ct);
            while (await reader.ReadAsync(Ct))
            {
                actual[$"{reader.GetString(0)}.{reader.GetString(1)}.{reader.GetString(2)}"] =
                    (reader.GetBoolean(3), reader.IsDBNull(4) ? null : reader.GetInt32(4));
            }
        }

        var problems = new List<string>();
        foreach (var (column, want) in expected)
        {
            if (!actual.TryGetValue(column, out var got))
            {
                problems.Add($"missing in SQL migrations: {column}");
            }
            else if (got != want)
            {
                problems.Add($"{column}: model nullable={want.Nullable} length={want.MaxLength}, database nullable={got.Nullable} length={got.MaxLength}");
            }
        }

        problems.AddRange(actual.Keys.Except(expected.Keys).Select(c => $"in database but not in the EF model: {c}"));
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }
}
