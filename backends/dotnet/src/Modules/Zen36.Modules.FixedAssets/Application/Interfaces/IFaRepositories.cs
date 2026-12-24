using Zen36.Modules.FixedAssets.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Application.Interfaces;

public interface IAssetCategoryRepository
{
    Task<IReadOnlyList<AssetCategory>> ListAsync(CancellationToken cancellationToken);

    Task<AssetCategory?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken);

    void Add(AssetCategory category);
}

public interface IFixedAssetRepository
{
    Task<IReadOnlyList<FixedAsset>> ListAsync(string? categoryCode, bool includeDisposed, CancellationToken cancellationToken);

    Task<FixedAsset?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>Tracked.</summary>
    Task<IReadOnlyList<FixedAsset>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Posted, not disposed, depreciation started by <paramref name="month"/>.</summary>
    Task<IReadOnlyList<FixedAsset>> ListInServiceAsync(DateOnly month, CancellationToken cancellationToken);

    void Add(FixedAsset asset);
}

public interface IDepreciationRunRepository
{
    /// <summary>Newest first, without their lines (one per asset, so a list would load thousands).</summary>
    Task<IReadOnlyList<DepreciationRun>> ListAsync(CancellationToken cancellationToken);

    Task<DepreciationRun?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>The latest run that was not rejected.</summary>
    Task<DepreciationRun?> LatestAsync(CancellationToken cancellationToken);

    Task<bool> AnyOpenAsync(CancellationToken cancellationToken);

    void Add(DepreciationRun run);
}

public interface IAssetDisposalRepository
{
    Task<IReadOnlyList<AssetDisposal>> ListAsync(CancellationToken cancellationToken);

    Task<AssetDisposal?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    Task<bool> AnyOpenAsync(Guid? assetId, CancellationToken cancellationToken);

    void Add(AssetDisposal disposal);
}

public interface IAssetAdjustmentRepository
{
    Task<IReadOnlyList<AssetAdjustment>> ListAsync(Guid? assetId, CancellationToken cancellationToken);

    Task<AssetAdjustment?> GetAsync(Guid id, bool track, CancellationToken cancellationToken);

    /// <summary>Not rejected and not yet posted; for one asset, or any when <paramref name="assetId"/> is null.</summary>
    Task<bool> AnyOpenAsync(Guid? assetId, CancellationToken cancellationToken);

    void Add(AssetAdjustment adjustment);
}

public interface IAssetTransferRepository
{
    Task<IReadOnlyList<AssetTransfer>> ListAsync(Guid assetId, CancellationToken cancellationToken);

    void Add(AssetTransfer transfer);
}

public interface IFaDocumentNumbers
{
    /// <summary>Next gap-free number in a series. Call inside <see cref="IFaUnitOfWork.InTransactionAsync{T}"/>.</summary>
    Task<long> NextAsync(string series, CancellationToken cancellationToken);
}

public interface IFaUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken);

    /// <summary>Row-locks (FOR UPDATE, in id order) until the transaction ends. Load the rows after locking.</summary>
    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;

    /// <summary>
    /// Serialises work that must not overlap (creating runs and disposals) until the transaction ends.
    /// </summary>
    Task LockAsync(string name, CancellationToken cancellationToken);
}
