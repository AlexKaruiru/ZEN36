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

// TODO(auth): approve/reject should also need a permission once roles exist.
public sealed class FixedAssetService(
    IFixedAssetRepository assets,
    IAssetCategoryRepository categories,
    IAssetTransferRepository transfers,
    IFaDocumentNumbers numbers,
    IChartOfAccounts chart,
    FaPoster poster,
    IFaUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<FixedAssetsOptions> options,
    IValidator<CreateAssetRequest> validator) : IFixedAssetService
{
    private int Decimals => options.CurrentValue.AmountDecimals;

    public async Task<IReadOnlyList<AssetDto>> ListAsync(string? categoryCode, bool includeDisposed, CancellationToken cancellationToken) =>
        (await assets.ListAsync(categoryCode?.Trim().ToUpperInvariant(), includeDisposed, cancellationToken)).Select(a => a.ToDto()).ToList();

    public async Task<Result<AssetDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await assets.GetAsync(id, false, cancellationToken) is { } a ? a.ToDto() : FaErrors.AssetNotFound(id);

    public async Task<Result<IReadOnlyList<ScheduleRowDto>>> ScheduleAsync(Guid id, int months, CancellationToken cancellationToken)
    {
        var asset = await assets.GetAsync(id, false, cancellationToken);
        if (asset is null)
        {
            return FaErrors.AssetNotFound(id);
        }

        var from = asset.DepreciatedToMonth?.AddMonths(1) ?? asset.DepreciationStartMonth;
        return asset.Project(from.AddMonths(Math.Clamp(months, 1, 600) - 1), Decimals)
            .Select(r => new ScheduleRowDto(r.Month, r.Charge, r.Accumulated, r.NetBookValue)).ToList();
    }

    public async Task<Result<AssetDto>> CreateAsync(CreateAssetRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var category = await categories.GetAsync(request.CategoryCode.Trim().ToUpperInvariant(), false, cancellationToken);
        if (category is null)
        {
            return FaErrors.CategoryNotFound(request.CategoryCode);
        }

        var funding = await chart.CheckAsync([(request.Terms.FundingAccountCode, AccountChecks.Funding)], cancellationToken);
        if (funding.IsFailure)
        {
            return funding.Error;
        }

        return await unitOfWork.InTransactionAsync<AssetDto>(async ct =>
        {
            var number = $"FA-{await numbers.NextAsync("asset", ct):D6}";
            var created = FixedAsset.Create(number, category, request.Name, request.Description, request.Location, request.SerialNumber, request.Terms.ToTerms(), Decimals);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var asset = created.Value;
            asset.ApplyApprovalPolicy(approvals, FixedAsset.RecordType, currentUser, clock.UtcNow);
            assets.Add(asset);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(asset, ct);
            return posted.IsFailure ? posted.Error : asset.ToDto();
        }, cancellationToken);
    }

    public async Task<Result<AssetDto>> CorrectAsync(Guid id, AssetTermsRequest request, CancellationToken cancellationToken)
    {
        var funding = await chart.CheckAsync([(request.FundingAccountCode, AccountChecks.Funding)], cancellationToken);
        if (funding.IsFailure)
        {
            return funding.Error;
        }

        return await WithLockedAsync(id, async (asset, ct) =>
        {
            var corrected = asset.Correct(request.ToTerms(), Decimals);
            if (corrected.IsFailure)
            {
                return corrected.Error;
            }

            asset.ApplyApprovalPolicy(approvals, FixedAsset.RecordType, currentUser, clock.UtcNow);
            await unitOfWork.SaveChangesAsync(ct);
            return await PostIfApprovedAsync(asset, ct);
        }, cancellationToken);
    }

    public async Task<Result<AssetDto>> UpdateDetailsAsync(Guid id, UpdateAssetDetailsRequest request, CancellationToken cancellationToken) =>
        await WithLockedAsync(id, async (asset, ct) =>
        {
            if (asset.IsDisposed)
            {
                return FaErrors.AssetNotInService(asset.Number);
            }

            var from = asset.Location;
            var updated = asset.UpdateDetails(request.Name, request.Description, request.Location, request.SerialNumber);
            if (updated.IsSuccess)
            {
                if (asset.Location != from)
                {
                    transfers.Add(new AssetTransfer(asset, from, clock.Today, "Location changed with the asset details."));
                }

                await unitOfWork.SaveChangesAsync(ct);
            }

            return updated;
        }, cancellationToken);

    public Task<Result<AssetDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (asset, ct) =>
        {
            var approved = asset.Approve(currentUser, request?.Remarks, clock.UtcNow);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(asset, ct);
        }, cancellationToken);

    public Task<Result<AssetDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (asset, ct) =>
        {
            var rejected = asset.Reject(currentUser, request?.Remarks, clock.UtcNow);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<AssetDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithLockedAsync(id, (asset, ct) =>
            asset.ReadyToPost ? PostIfApprovedAsync(asset, ct) : Task.FromResult<Result>(FaErrors.NotPostable(asset.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? FaErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    /// <summary>Moves the asset to another location and keeps the history. No approval and no journal: the value does not change.</summary>
    public Task<Result<AssetDto>> TransferAsync(Guid id, TransferAssetRequest request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (asset, ct) =>
        {
            if (request.Reason?.Trim().Length > 200)
            {
                return FaErrors.TransferInvalid(asset.Number);
            }

            var moved = asset.MoveTo(request.ToLocation);
            if (moved.IsFailure)
            {
                return moved.Error;
            }

            transfers.Add(new AssetTransfer(asset, moved.Value, request.Date, request.Reason));
            await unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
        }, cancellationToken);

    public async Task<Result<IReadOnlyList<AssetTransferDto>>> TransfersAsync(Guid id, CancellationToken cancellationToken) =>
        await assets.GetAsync(id, false, cancellationToken) is null
            ? FaErrors.AssetNotFound(id)
            : Result<IReadOnlyList<AssetTransferDto>>.Success((await transfers.ListAsync(id, cancellationToken)).Select(t => t.ToDto()).ToList());

    private Task<Result> PostIfApprovedAsync(FixedAsset asset, CancellationToken ct) =>
        asset.ReadyToPost
            ? poster.PostAsync(asset, FixedAsset.RecordType, asset.AcquisitionDate, $"Acquisition {asset.Number} {asset.Name}", asset.AcquisitionLines(), Result.Success, ct)
            : Task.FromResult(Result.Success());

    private Task<Result<AssetDto>> WithLockedAsync(Guid id, Func<FixedAsset, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<AssetDto>(async ct =>
        {
            await unitOfWork.LockAsync<FixedAsset>([id], ct);
            var asset = await assets.GetAsync(id, true, ct);
            if (asset is null)
            {
                return FaErrors.AssetNotFound(id);
            }

            var done = await work(asset, ct);
            return done.IsFailure ? done.Error : asset.ToDto();
        }, cancellationToken);
}
