using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Desk.Application;
using Zen36.Modules.Desk.Infrastructure;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Reporting;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Desk;

/// <summary>Registers staff tickets (licence code "desk"). Tickets of customers are the CRM's.</summary>
public sealed class DeskModule : IModule
{
    public string Code => "desk";

    public string Name => "Staff tickets";

    /// <summary>Same as modules/desk.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions => [TicketService.Use, TicketService.ManageAll, DeskPerformanceService.Permission, "desk.setup.manage"];

    private static readonly DeskOptions Standard = new();

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
        [Setting.Number("Desk:AutoCloseDays", Standard.AutoCloseDays, 0, 365), Setting.Number("Desk:MaxFileMegabytes", Standard.MaxFileMegabytes, 1, 90)];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<DeskDbContext>(configuration);
        services.ConfigureLive<DeskOptions>(configuration.GetSection(DeskOptions.SectionName));
        services.AddScoped<IDeskStore, EfDeskStore>();
        services.AddScoped<ITicketFileStore, TicketFileStore>();
        services.AddScoped<DeskSetupService>();
        services.AddScoped<TicketService>();
        services.AddScoped<DeskPerformanceService>();
        services.AddScoped<IReportSource>(sp => sp.GetRequiredService<DeskPerformanceService>());
        services.AddScoped<INoticeSource, DeskNotices>();
        services.AddScoped<DeskDeadlines>();
        services.AddHostedService<DeskWorker>();
    }

    /// <summary>Runs db/postgres/migrations/desk/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(DeskModule).Assembly, DeskDbContext.SchemaName, cancellationToken);
}
