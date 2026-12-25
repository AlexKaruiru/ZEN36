using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Healthcare.Application;
using Zen36.Modules.Healthcare.Infrastructure;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Healthcare;

/// <summary>Registers the hospital pack (licence code "hms"). Needs the Ledger ("fin") for billing and Inventory ("inv") for dispensing.</summary>
public sealed class HealthcareModule : IModule
{
    public string Code => "hms";

    public string Name => "Healthcare (hospitals)";

    /// <summary>Same as modules/hms.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "hms.setup.manage", "hms.patients.view", "hms.patients.manage", "hms.appointments", "hms.triage", "hms.clinical", "hms.lab", "hms.lab.verify",
        "hms.pharmacy", "hms.wards", "hms.billing", "hms.claims", "hms.reports.view",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Account("Healthcare:ReceivableAccountCode", "Asset"), Setting.Warehouse("Healthcare:PharmacyWarehouseCode"),
        Setting.Account("Healthcare:DrugCostAccountCode", "Expense"),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<HealthcareDbContext>(configuration);
        services.ConfigureLive<HealthcareOptions>(configuration.GetSection(HealthcareOptions.SectionName));

        services.AddScoped<IHospitalRepository, EfHospitalRepository>();
        services.AddScoped<IHospitalUnitOfWork, EfHospitalUnitOfWork>();
        services.AddScoped<HospitalSetupService>();
        services.AddScoped<CareService>();
        services.AddScoped<HospitalBillingService>();
        services.AddScoped<HospitalDeskService>();
        services.AddScoped<Zen36.SharedKernel.Reporting.IReportSource, HospitalReportSource>();
    }

    /// <summary>Runs db/postgres/migrations/hms/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(HealthcareModule).Assembly, HealthcareDbContext.SchemaName, cancellationToken);
}
