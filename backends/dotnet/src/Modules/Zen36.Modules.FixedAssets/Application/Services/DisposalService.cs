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

// Not yet: partial disposal, transfer between locations/branches with history, sale invoice via AR.
public sealed class DisposalService(
    IAssetDisposalRepository disposals,
    IDepreciationRunRepository runs,
    IAssetAdjustmentRepository adjustments,
    IFixedAssetRepository assets,
    IFaDocumentNumbers numbers,
    IChartOfAccounts chart,
    FaPoster poster,
    IFaUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<FixedAssetsOptions> options,
    IValidator<CreateDisposalRequest> validator) : IDisposalService
{
    public async Task<IReadOnlyList<DisposalDto>> ListAsync(CancellationToken cancellationToken) =>
        (await disposals.ListAsync(cancellationToken)).Select(d => d.ToDto()).ToList();

    public async Task<Result<DisposalDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await disposals.GetAsync(id, false, cancellationToken) is { } d ? d.ToDto() : FaErrors.DisposalNotFound(id);

    public async Task<Result<DisposalDto>> CreateAsync(CreateDisposalRequest request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        if (request.Proceeds > 0 && !string.IsNullOrWhiteSpace(request.ProceedsAccountCode))
        {
            var account = await chart.CheckAsync([(request.ProceedsAccountCode, AccountChecks.Asset)], cancellationToken);
            if (account.IsFailure)
            {
                return account.Error;
            }
        }

        return await unitOfWork.InTransactionAsync<DisposalDto>(async ct =>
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

            if (await disposals.AnyOpenAsync(asset.Id, ct))
            {
                return FaErrors.DisposalOpen(asset.Number);
            }

            if (await adjustments.AnyOpenAsync(asset.Id, ct))
            {
                return FaErrors.AdjustmentOpen(asset.Number);
            }

            var number = $"DSP-{await numbers.NextAsync("disposal", ct):D6}";
            var created = AssetDisposal.Create(number, asset, request.DisposalDate, request.Proceeds, request.ProceedsAccountCode, request.Reason, options.CurrentValue.AmountDecimals);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var disposal = created.Value;
            disposal.ApplyApprovalPolicy(approvals, AssetDisposal.RecordType, currentUser, clock.UtcNow);
            disposals.Add(disposal);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(disposal, asset, ct);
            return posted.IsFailure ? posted.Error : disposal.ToDto();
        }, cancellationToken);
    }

    public Task<Result<DisposalDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (disposal, asset, ct) =>
        {
            var approved = disposal.Approve(currentUser, request?.Remarks, clock.UtcNow);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(disposal, asset, ct);
        }, cancellationToken);

    public Task<Result<DisposalDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (disposal, _, ct) =>
        {
            var rejected = disposal.Reject(currentUser, request?.Remarks, clock.UtcNow);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<DisposalDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithLockedAsync(id, (disposal, asset, ct) =>
            disposal.ReadyToPost ? PostIfApprovedAsync(disposal, asset, ct) : Task.FromResult<Result>(FaErrors.NotPostable(disposal.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? FaErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    private Task<Result> PostIfApprovedAsync(AssetDisposal disposal, FixedAsset asset, CancellationToken ct) =>
        disposal.ReadyToPost
            ? poster.PostAsync(disposal, AssetDisposal.RecordType, disposal.DisposalDate, $"Disposal of {asset.Number} {asset.Name}", disposal.JournalLines(asset), () => disposal.Apply(asset), ct)
            : Task.FromResult(Result.Success());

    private Task<Result<DisposalDto>> WithLockedAsync(Guid id, Func<AssetDisposal, FixedAsset, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<DisposalDto>(async ct =>
        {
            await unitOfWork.LockAsync<AssetDisposal>([id], ct);
            var disposal = await disposals.GetAsync(id, true, ct);
            if (disposal is null)
            {
                return FaErrors.DisposalNotFound(id);
            }

            await unitOfWork.LockAsync<FixedAsset>([disposal.AssetId], ct);
            var asset = await assets.GetAsync(disposal.AssetId, true, ct);
            if (asset is null)
            {
                return FaErrors.AssetNotFound(disposal.AssetId);
            }

            var done = await work(disposal, asset, ct);
            return done.IsFailure ? done.Error : disposal.ToDto();
        }, cancellationToken);
}
