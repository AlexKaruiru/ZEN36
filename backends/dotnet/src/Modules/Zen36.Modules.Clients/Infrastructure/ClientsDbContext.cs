using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;

namespace Zen36.Modules.Clients.Infrastructure;

public sealed class ClientsDbContext(DbContextOptions<ClientsDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "clients";

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) => modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClientsDbContext).Assembly);
}

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class ClientsDesignTimeFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<ClientsDbContext>
{
    public ClientsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ClientsDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new ClientsDbContext(options.Options);
    }
}
