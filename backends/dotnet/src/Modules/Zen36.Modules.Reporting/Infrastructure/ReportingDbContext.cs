using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Reporting.Domain;

namespace Zen36.Modules.Reporting.Infrastructure;

public sealed class ReportingDbContext(DbContextOptions<ReportingDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "rpt";

    public DbSet<ReportRun> Runs => Set<ReportRun>();

    public DbSet<ReportFile> Files => Set<ReportFile>();

    public DbSet<ReportSchedule> Schedules => Set<ReportSchedule>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ReportingDbContext).Assembly);
}
