using FluentValidation;
using Microsoft.Extensions.Options;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Application.Validators;
using Zen36.Modules.FixedAssets.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Application.Services;

/// <summary>Additions, revaluations and impairments of posted assets. Same flow as disposals: create → approve → post.</summary>
// Not yet: revaluation down against an existing reserve, reversal of an impairment, revaluing accumulated depreciation.
public sealed class AdjustmentService(
    IAssetAdjustmentRepository adjustments,
    IAssetDisposalRepository disposals,
    IDepreciationRunRepository runs,
    IFixedAssetRepository assets,
    IFaDocumentNumbers numbers,
    IChartOfAccounts chart,
    FaPoster poster,
    IFaUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<FixedAssetsOptions> options,
    IValidator<CreateAdjustmentRequest> validator) : IAdjustmentService
{
    public async Task<IReadOnlyList<AdjustmentDto>> ListAsync(Guid? assetId, CancellationToken cancellationToken) =>
        (await adjustments.ListAsync(assetId, cancellationToken)).Select(a => a.ToDto()).ToList();

    public async Task<Result<AdjustmentDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await adjustments.GetAsync(id, false, cancellationToken) is { } a ? a.ToDto() : FaErrors.AdjustmentNotFound(id);

    public async Task<Result<AdjustmentDto>> CreateAsync(CreateAdjustmentRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var contraTypes = request.Kind switch
        {
            AdjustmentKind.Addition => AccountChecks.Funding,
            AdjustmentKind.Revaluation => AccountChecks.Equity,
            _ => AccountChecks.Expense,
        };
        var account = await chart.CheckAsync([(request.ContraAccountCode, contraTypes)], cancellationToken);
        if (account.IsFailure)
        {
            return account.Error;
        }

        return await unitOfWork.InTransactionAsync<AdjustmentDto>(async ct =>
        {
            await unitOfWork.LockAsync(DepreciationService.ChangeLock, ct);
            if (await runs.AnyOpenAsync(ct))
            {
                return FaErrors.RunPending;
            }

            await unitOfWork.LockAsync<FixedAsset>([request.AssetId], ct);
            var asset = await assets.GetAsync(request.AssetId, true, ct);
            if (asset is null)
            {
                return FaErrors.AssetNotFound(request.AssetId);
            }

            if (await adjustments.AnyOpenAsync(asset.Id, ct))
            {
                return FaErrors.AdjustmentOpen(asset.Number);
            }

            if (await disposals.AnyOpenAsync(asset.Id, ct))
            {
                return FaErrors.DisposalOpen(asset.Number);
            }

            var number = $"ADJ-{await numbers.NextAsync("adjustment", ct):D6}";
            var created = AssetAdjustment.Create(
                number, asset, request.Kind, request.Date, request.Amount, request.ContraAccountCode, request.Reason, options.CurrentValue.AmountDecimals);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var adjustment = created.Value;
            adjustment.ApplyApprovalPolicy(approvals, AssetAdjustment.RecordType, currentUser, clock.UtcNow);
            adjustments.Add(adjustment);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(adjustment, asset, ct);
            return posted.IsFailure ? posted.Error : adjustment.ToDto();
        }, cancellationToken);
    }

    public Task<Result<AdjustmentDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (adjustment, asset, ct) =>
        {
            var approved = adjustment.Approve(currentUser, request?.Remarks, clock.UtcNow);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(adjustment, asset, ct);
        }, cancellationToken);

    public Task<Result<AdjustmentDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (adjustment, _, ct) =>
        {
            var rejected = adjustment.Reject(currentUser, request?.Remarks, clock.UtcNow);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<AdjustmentDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithLockedAsync(id, (adjustment, asset, ct) =>
            adjustment.ReadyToPost ? PostIfApprovedAsync(adjustment, asset, ct) : Task.FromResult<Result>(FaErrors.NotPostable(adjustment.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? FaErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    private Task<Result> PostIfApprovedAsync(AssetAdjustment adjustment, FixedAsset asset, CancellationToken ct) =>
        adjustment.ReadyToPost
            ? poster.PostAsync(adjustment, AssetAdjustment.RecordType, adjustment.Date, $"{adjustment.Kind} of {asset.Number} {asset.Name}", adjustment.JournalLines(asset), () => adjustment.Apply(asset), ct)
            : Task.FromResult(Result.Success());

    private Task<Result<AdjustmentDto>> WithLockedAsync(Guid id, Func<AssetAdjustment, FixedAsset, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<AdjustmentDto>(async ct =>
        {
            await unitOfWork.LockAsync<AssetAdjustment>([id], ct);
            var adjustment = await adjustments.GetAsync(id, true, ct);
            if (adjustment is null)
            {
                return FaErrors.AdjustmentNotFound(id);
            }

            await unitOfWork.LockAsync<FixedAsset>([adjustment.AssetId], ct);
            var asset = await assets.GetAsync(adjustment.AssetId, true, ct);
            if (asset is null)
            {
                return FaErrors.AssetNotFound(adjustment.AssetId);
            }

            var done = await work(adjustment, asset, ct);
            return done.IsFailure ? done.Error : adjustment.ToDto();
        }, cancellationToken);
}
