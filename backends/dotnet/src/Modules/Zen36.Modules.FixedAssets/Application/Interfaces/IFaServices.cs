using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Application.Interfaces;

public interface IAssetCategoryService
{
    /// <summary>Active GL accounts, names only: for users who may not see the ledger.</summary>
    Task<IReadOnlyList<AssetAccountDto>> ListAccountsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<AssetCategoryDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<AssetCategoryDto>> GetAsync(string code, CancellationToken cancellationToken);

    Task<Result<AssetCategoryDto>> CreateAsync(CreateAssetCategoryRequest request, CancellationToken cancellationToken);

    Task<Result<AssetCategoryDto>> UpdateAsync(string code, UpdateAssetCategoryRequest request, CancellationToken cancellationToken);

    Task<Result<AssetCategoryDto>> SetActiveAsync(string code, bool active, CancellationToken cancellationToken);
}

public interface IFixedAssetService
{
    Task<IReadOnlyList<AssetDto>> ListAsync(string? categoryCode, bool includeDisposed, CancellationToken cancellationToken);

    Task<Result<AssetDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<ScheduleRowDto>>> ScheduleAsync(Guid id, int months, CancellationToken cancellationToken);

    Task<Result<AssetDto>> CreateAsync(CreateAssetRequest request, CancellationToken cancellationToken);

    Task<Result<AssetDto>> CorrectAsync(Guid id, AssetTermsRequest request, CancellationToken cancellationToken);

    Task<Result<AssetDto>> UpdateDetailsAsync(Guid id, UpdateAssetDetailsRequest request, CancellationToken cancellationToken);

    Task<Result<AssetDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<AssetDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<AssetDto>> PostAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<AssetDto>> TransferAsync(Guid id, TransferAssetRequest request, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<AssetTransferDto>>> TransfersAsync(Guid id, CancellationToken cancellationToken);
}

public interface IAdjustmentService
{
    Task<IReadOnlyList<AdjustmentDto>> ListAsync(Guid? assetId, CancellationToken cancellationToken);

    Task<Result<AdjustmentDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<AdjustmentDto>> CreateAsync(CreateAdjustmentRequest request, CancellationToken cancellationToken);

    Task<Result<AdjustmentDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<AdjustmentDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<AdjustmentDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}

public interface IDepreciationService
{
    /// <summary>What a run would charge; without a month, for the next one that is due (at the latest the current month).</summary>
    Task<Result<DepreciationRunDto>> PreviewAsync(DateOnly? month, CancellationToken cancellationToken);

    Task<IReadOnlyList<DepreciationRunDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<DepreciationRunDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<DepreciationRunDto>> CreateAsync(CreateDepreciationRunRequest request, CancellationToken cancellationToken);

    Task<Result<DepreciationRunDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<DepreciationRunDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<DepreciationRunDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}

public interface IDisposalService
{
    Task<IReadOnlyList<DisposalDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<DisposalDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<DisposalDto>> CreateAsync(CreateDisposalRequest request, CancellationToken cancellationToken);

    Task<Result<DisposalDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<DisposalDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<DisposalDto>> PostAsync(Guid id, CancellationToken cancellationToken);
}
