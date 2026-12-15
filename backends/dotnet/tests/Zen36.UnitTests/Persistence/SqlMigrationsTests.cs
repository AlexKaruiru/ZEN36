using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Ledger;
using Zen36.Modules.Ledger.Infrastructure;

namespace Zen36.UnitTests.Persistence;

public sealed class SqlMigrationsTests
{
    [Fact]
    public void Ledger_migrations_are_embedded_in_order()
    {
        var migrations = SqlMigrationSource.FromAssembly(typeof(LedgerModule).Assembly, LedgerDbContext.SchemaName);

        Assert.True(migrations.Count >= 2);
        Assert.Equal(Enumerable.Range(1, migrations.Count), migrations.Select(m => m.Version));
        Assert.Equal("001_initial", migrations[0].Name);
        Assert.Contains("CREATE TABLE ledger.accounts", migrations[0].Sql, StringComparison.Ordinal);
    }

    [Fact]
    public void Migrations_never_manage_transactions_themselves()
    {
        foreach (var m in SqlMigrationSource.FromAssembly(typeof(LedgerModule).Assembly, LedgerDbContext.SchemaName))
        {
            Assert.DoesNotMatch(@"(?im)^\s*(BEGIN|COMMIT|START TRANSACTION)\s*;", m.Sql);
        }
    }

    [Fact]
    public void Checksum_ignores_line_endings_and_bom()
    {
        var unix = SqlMigration.ComputeChecksum("SELECT 1;\nSELECT 2;\n");

        Assert.Equal(unix, SqlMigration.ComputeChecksum("SELECT 1;\r\nSELECT 2;\r\n"));
        Assert.Equal(unix, SqlMigration.ComputeChecksum("\uFEFFSELECT 1;\nSELECT 2;\n"));
        Assert.Matches("^[0-9a-f]{64}$", unix);
    }

    [Fact]
    public void Checksum_changes_when_content_changes() =>
        Assert.NotEqual(SqlMigration.ComputeChecksum("SELECT 1;"), SqlMigration.ComputeChecksum("SELECT 2;"));
}
