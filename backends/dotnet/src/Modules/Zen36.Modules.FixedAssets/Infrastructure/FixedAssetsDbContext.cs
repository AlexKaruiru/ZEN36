using Microsoft.EntityFrameworkCore;
using Zen36.Infrastructure.Common.Persistence;
using Zen36.Modules.FixedAssets.Domain;

namespace Zen36.Modules.FixedAssets.Infrastructure;

public sealed class FixedAssetsDbContext(DbContextOptions<FixedAssetsDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "fa";

    public DbSet<AssetCategory> Categories => Set<AssetCategory>();

    public DbSet<FixedAsset> Assets => Set<FixedAsset>();

    public DbSet<DepreciationRun> DepreciationRuns => Set<DepreciationRun>();

    public DbSet<AssetDisposal> Disposals => Set<AssetDisposal>();

    public DbSet<AssetAdjustment> Adjustments => Set<AssetAdjustment>();

    public DbSet<AssetTransfer> Transfers => Set<AssetTransfer>();

    internal DbSet<FaDocumentCounter> DocumentCounters => Set<FaDocumentCounter>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FixedAssetsDbContext).Assembly);
}

/// <summary>Gap-free numbers per document series (asset, disposal). Used only through raw SQL.</summary>
internal sealed class FaDocumentCounter
{
    public string Series { get; set; } = string.Empty;

    public long LastNumber { get; set; }
}
