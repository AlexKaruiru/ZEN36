using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Zen36.Infrastructure.Common.Persistence;

namespace Zen36.Modules.Pos.Infrastructure;

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class PosDesignTimeFactory : IDesignTimeDbContextFactory<PosDbContext>
{
    public PosDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PosDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new PosDbContext(options.Options);
    }
}
