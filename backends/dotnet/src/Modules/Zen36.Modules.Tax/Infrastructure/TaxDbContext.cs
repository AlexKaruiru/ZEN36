using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;

namespace Zen36.Modules.Tax.Infrastructure;

public sealed class TaxDbContext(DbContextOptions<TaxDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "tax";

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TaxDbContext).Assembly);
}

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class TaxDesignTimeFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<TaxDbContext>
{
    public TaxDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TaxDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new TaxDbContext(options.Options);
    }
}
