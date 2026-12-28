using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;

namespace Zen36.Modules.Desk.Infrastructure;

public sealed class DeskDbContext(DbContextOptions<DeskDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "desk";
    internal const string TicketNumbers = "ticket_numbers";

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(TicketNumbers);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DeskDbContext).Assembly);
    }
}

/// <summary>Lets `dotnet ef` (zen.ps1 migration / model-sql) build the context without a database or the Host.</summary>
public sealed class DeskDesignTimeFactory : Microsoft.EntityFrameworkCore.Design.IDesignTimeDbContextFactory<DeskDbContext>
{
    public DeskDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<DeskDbContext>();
        ModuleDbContextExtensions.Configure(options, "Host=localhost;Database=zen36_design");
        return new DeskDbContext(options.Options);
    }
}
