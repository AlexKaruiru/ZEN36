using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Hr.Domain;

namespace Zen36.Modules.Hr.Infrastructure;

public sealed class HrDbContext(DbContextOptions<HrDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "hr";

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<PayItem> PayItems => Set<PayItem>();

    public DbSet<PayrollRun> Runs => Set<PayrollRun>();

    internal DbSet<HrDocumentCounter> DocumentCounters => Set<HrDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HrDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (PAY). Used only through raw SQL.</summary>
internal sealed class HrDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
