using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Reporting.Application;
using Zen36.Modules.Reporting.Application.Engines;
using Zen36.Modules.Reporting.Application.Services;
using Zen36.Modules.Reporting.Infrastructure;

namespace Zen36.Modules.Reporting;

/// <summary>
/// Reporting (licence code "rpt"): one catalogue over the reports every switched-on module declares (IReportSource in
/// SharedKernel), engines that turn a dataset into a file, stored runs and schedules. Business modules never reference
/// this module or an engine library.
/// </summary>
public sealed class ReportingModule : IModule
{
    public string Code => "rpt";

    public string Name => "Reporting";

    /// <summary>Same as modules/rpt.json. Each report carries its own permission from its module.</summary>
    public IReadOnlyList<string> Permissions => [ReportService.ViewAllRuns, ReportService.ManageSchedules];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<ReportingDbContext>(configuration);
        var section = configuration.GetSection(ReportingOptions.SectionName);
        services.Configure<ReportingOptions>(section);

        services.AddSingleton<IReportEngine, CsvReportEngine>();
        services.AddSingleton<IReportEngine, HtmlReportEngine>();
        services.AddScoped<IReportingRepository, EfReportingRepository>();
        services.AddScoped<IReportService, ReportService>();

        if (section.GetValue(nameof(ReportingOptions.SchedulerEnabled), true))
        {
            services.AddHostedService<ReportScheduler>();
        }
    }

    /// <summary>Runs db/postgres/migrations/rpt/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(ReportingModule).Assembly, ReportingDbContext.SchemaName, cancellationToken);
}
