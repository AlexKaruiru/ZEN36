using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.Ledger.Contracts;
using Zen36.Modules.Pos.Application.Interfaces;
using Zen36.Modules.Pos.Application.Services;
using Zen36.Modules.Pos.Infrastructure;
using Zen36.Modules.Pos.Infrastructure.Repositories.Ef;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.Pos;

/// <summary>Registers Point of Sale (licence code "pos"). Needs the Ledger ("fin") and Inventory ("inv").</summary>
public sealed class PosModule : IModule
{
    public string Code => "pos";

    public string Name => "Point of Sale";

    /// <summary>Same as modules/pos.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "pos.setup.manage", "pos.shifts.open", "pos.shifts.close", "pos.sales.create",
        "pos.sales.void", "pos.shifts.view_all", "pos.posting.retry",
        "pos.view", "pos.prices.change",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Account("Pos:RevenueAccountCode", "Income"), Setting.Account("Pos:CostOfSalesAccountCode", "Expense"),
        Setting.Account("Pos:CashOverShortAccountCode", "Expense", "Income"),
    ];

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<PosDbContext>(configuration);
        services.Configure<PosOptions>(configuration.GetSection(PosOptions.SectionName));

        services.AddScoped<IPosRepository, EfPosRepository>();
        services.AddScoped<IPosUnitOfWork, EfPosUnitOfWork>();
        services.AddScoped<IPosService, PosService>();
        services.AddScoped<IHeldSaleService, HeldSaleService>();
        services.AddScoped<ICashMovementService, CashMovementService>();
        services.AddScoped<ITillCatalogService, TillCatalogService>();
        services.AddScoped<ITaxDocumentSource, TillTaxDocuments>();

        services.AddValidatorsFromAssemblyContaining<PosModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/pos/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(PosModule).Assembly, PosDbContext.SchemaName, cancellationToken);
}
