using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Tax.Application;
using Zen36.Modules.Tax.Infrastructure;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Tax;

/// <summary>Registers Tax (licence code "tax"): Kenya tax compliance over the Ledger ("fin"), which keeps tax codes and VAT maths.</summary>
public sealed class TaxModule : IModule
{
    public string Code => "tax";

    public string Name => "Tax compliance";

    /// <summary>Same as modules/tax.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions => ["tax.view", "tax.manage", "tax.returns.prepare", "tax.returns.file", "tax.etims.send"];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Text("Tax:Pin", null, 20),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<TaxDbContext>(configuration);
        services.ConfigureLive<TaxOptions>(configuration.GetSection(TaxOptions.SectionName));

        services.AddScoped<ITaxRepository, EfTaxRepository>();
        services.AddScoped<ITaxUnitOfWork, EfTaxUnitOfWork>();
        services.AddScoped<IEtimsGateway, ConfiguredEtimsGateway>();
        services.AddScoped<ITaxComplianceService, TaxComplianceService>();
        services.AddScoped<IEtimsService, EtimsService>();
        services.AddScoped<Zen36.SharedKernel.Reporting.IReportSource, TaxReportSource>();
        services.AddScoped<Zen36.SharedKernel.Notifications.IReminderSource, TaxReminders>();
    }

    /// <summary>Runs db/postgres/migrations/tax/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(TaxModule).Assembly, TaxDbContext.SchemaName, cancellationToken);
}
