using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Zen36.Infrastructure.Common.Modularity;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Application.Services;
using Zen36.Modules.FixedAssets.Domain;
using Zen36.Modules.FixedAssets.Infrastructure.Repositories.Ef;
using Zen36.Modules.FixedAssets.Infrastructure;
using Zen36.SharedKernel.Notifications;
using Zen36.SharedKernel.Settings;

namespace Zen36.Modules.FixedAssets;

/// <summary>Registers Fixed assets (licence code "fa"). Needs the Ledger ("fin", always on) for posting.</summary>
public sealed class FixedAssetsModule : IModule
{
    public string Code => "fa";

    public string Name => "Fixed assets";

    /// <summary>Same as modules/fa.json (a unit test keeps them equal).</summary>
    public IReadOnlyList<string> Permissions =>
    [
        "fa.categories.edit", "fa.assets.view", "fa.assets.edit", "fa.assets.approve",
        "fa.depreciation.run", "fa.depreciation.approve", "fa.disposals.edit", "fa.disposals.approve",
        "fa.adjustments.edit", "fa.adjustments.approve", "fa.assets.transfer",
    ];

    /// <inheritdoc />
    public IReadOnlyList<SettingDefinition> Settings =>
    [
        Setting.Approval(FixedAsset.RecordType), Setting.Approval(DepreciationRun.RecordType), Setting.Approval(AssetAdjustment.RecordType),
        Setting.Approval(AssetDisposal.RecordType),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ApprovalNotice> ApprovalNotices =>
    [
        ApprovalNotice.For<FixedAsset>("fa.assets.approve", "/fa/assets/:id", FixedAsset.RecordType, r => r.Number, about: r => r.Name, amount: r => (r.Cost, null)),
        ApprovalNotice.For<DepreciationRun>("fa.depreciation.approve", "/fa/depreciation-runs/:id", DepreciationRun.RecordType, r => r.Number, amount: r => (r.Total, null)),
        ApprovalNotice.For<AssetAdjustment>("fa.adjustments.approve", "/fa/adjustments/:id", AssetAdjustment.RecordType, r => r.Number, about: r => r.AssetNumber, amount: r => (r.Amount, null)),
        ApprovalNotice.For<AssetDisposal>("fa.disposals.approve", "/fa/disposals/:id", AssetDisposal.RecordType, r => r.Number, about: r => r.AssetNumber, amount: r => (r.Proceeds, null)),
    ];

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
