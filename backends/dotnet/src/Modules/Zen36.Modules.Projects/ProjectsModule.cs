using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Projects.Application;
using Zen36.Modules.Projects.Contracts;
using Zen36.Modules.Projects.Infrastructure;

namespace Zen36.Modules.Projects;

/// <summary>Registers projects and job costing (licence code "prj"). Needs the Ledger ("fin") for customers and invoices.</summary>
public sealed class ProjectsModule : IModule
{
    public string Code => "prj";

    public string Name => "Projects and job costing";

    /// <summary>Same as modules/prj.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
        ["prj.projects.view", "prj.projects.manage", "prj.time.log", "prj.time.approve", "prj.costs.manage", "prj.billing", "prj.reports.view"];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<ProjectsDbContext>(configuration);
        services.AddScoped<IProjectRepository, EfProjectRepository>();
        services.AddScoped<IProjectUnitOfWork, EfProjectUnitOfWork>();
        services.AddScoped<ProjectService>();
        services.AddScoped<ProjectChoicesService>();
        services.AddScoped<IProjectCosting>(sp => sp.GetRequiredService<ProjectService>());
        services.AddScoped<Zen36.SharedKernel.Reporting.IReportSource, ProjectReportSource>();
        services.AddScoped<Zen36.SharedKernel.Notifications.IReminderSource, ProjectReminders>();
        services.AddScoped<Zen36.SharedKernel.Notifications.IWaitingSource, ProjectWaiting>();
    }

    /// <summary>Runs db/postgres/migrations/prj/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(ProjectsModule).Assembly, ProjectsDbContext.SchemaName, cancellationToken);
}
