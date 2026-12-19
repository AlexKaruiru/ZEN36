using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Zen36.Infrastructure.Common.Persistence;

namespace Zen36.Modules.Inventory.Infrastructure;

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class InventoryDesignTimeFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new InventoryDbContext(options.Options);
    }
}
