using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Application.Services;
using Zen36.Modules.FixedAssets.Infrastructure;
using Zen36.Modules.FixedAssets.Infrastructure.Repositories.Ef;

namespace Zen36.Modules.FixedAssets;

/// <summary>Registers Fixed assets (licence code "fa"). Needs the Ledger ("fin", always on) for posting.</summary>
public sealed class FixedAssetsModule : IModule
{
    public string Code => "fa";

    public string Name => "Fixed assets";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<FixedAssetsDbContext>(configuration);
        services.Configure<FixedAssetsOptions>(configuration.GetSection(FixedAssetsOptions.SectionName));

        services.AddScoped<IAssetCategoryRepository, EfAssetCategoryRepository>();
        services.AddScoped<IFixedAssetRepository, EfFixedAssetRepository>();
        services.AddScoped<IDepreciationRunRepository, EfDepreciationRunRepository>();
        services.AddScoped<IAssetDisposalRepository, EfAssetDisposalRepository>();
        services.AddScoped<IAssetAdjustmentRepository, EfAssetAdjustmentRepository>();
        services.AddScoped<IAssetTransferRepository, EfAssetTransferRepository>();
        services.AddScoped<IFaDocumentNumbers, EfFaDocumentNumbers>();
        services.AddScoped<IFaUnitOfWork, EfFaUnitOfWork>();

        services.AddScoped<FaPoster>();
        services.AddScoped<IAssetCategoryService, AssetCategoryService>();
        services.AddScoped<IFixedAssetService, FixedAssetService>();
        services.AddScoped<IDepreciationService, DepreciationService>();
        services.AddScoped<IDisposalService, DisposalService>();
        services.AddScoped<IAdjustmentService, AdjustmentService>();

        services.AddValidatorsFromAssemblyContaining<FixedAssetsModule>(includeInternalTypes: true);
    }

    /// <summary>Runs db/postgres/migrations/fa/*.sql (embedded in this assembly by the csproj).</summary>
    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.RunSqlMigrationsAsync(typeof(FixedAssetsModule).Assembly, FixedAssetsDbContext.SchemaName, cancellationToken);
}
