using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Zen36.Infrastructure.Common.Persistence;

namespace Zen36.Modules.FixedAssets.Infrastructure;

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class FixedAssetsDesignTimeFactory : IDesignTimeDbContextFactory<FixedAssetsDbContext>
{
    public FixedAssetsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FixedAssetsDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new FixedAssetsDbContext(options.Options);
    }
}
