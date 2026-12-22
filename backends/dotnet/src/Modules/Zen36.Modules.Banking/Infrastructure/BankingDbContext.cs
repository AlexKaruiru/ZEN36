using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;

namespace Zen36.Modules.Banking.Infrastructure;

public sealed class BankingDbContext(DbContextOptions<BankingDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "bnk";

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BankingDbContext).Assembly);
}

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class BankingDesignTimeFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<BankingDbContext>
{
    public BankingDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<BankingDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new BankingDbContext(options.Options);
    }
}
