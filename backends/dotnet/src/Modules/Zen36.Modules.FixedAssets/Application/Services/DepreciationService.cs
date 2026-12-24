using Microsoft.Extensions.Options;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Domain;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.Modules.FixedAssets.Application.Services;

// Not yet: per-day (pro-rata) depreciation, units-of-production, revaluation/impairment, tax depreciation book.
public sealed class DepreciationService(
    IDepreciationRunRepository runs,
    IAssetDisposalRepository disposals,
    IAssetAdjustmentRepository adjustments,
    IFixedAssetRepository assets,
    FaPoster poster,
    IFaUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    IClock clock,
    IApprovalPolicy approvals,
    IOptionsMonitor<FixedAssetsOptions> options) : IDepreciationService
{
    /// <summary>Taken by run, disposal and adjustment creation, so none starts while another is open.</summary>
    public const string ChangeLock = "fa.runs_and_disposals";

    private int Decimals => options.CurrentValue.AmountDecimals;

    public async Task<Result<DepreciationRunDto>> PreviewAsync(DateOnly? month, CancellationToken cancellationToken)
    {
        var wanted = month ?? FixedAsset.FirstOfMonth(clock.Today);
        var inService = await assets.ListInServiceAsync(wanted, cancellationToken);
        if (month is null && await runs.LatestAsync(cancellationToken) is { } latest)
        {
            wanted = FirstDue(inService, latest.Month.AddMonths(1), wanted) ?? wanted;
        }

        var run = DepreciationRun.Create(wanted, inService, Decimals);
        return run.IsFailure ? run.Error : run.Value.ToDto(preview: true);
    }

    public async Task<IReadOnlyList<DepreciationRunDto>> ListAsync(CancellationToken cancellationToken) =>
        (await runs.ListAsync(cancellationToken)).Select(r => r.ToDto()).ToList();

    public async Task<Result<DepreciationRunDto>> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await runs.GetAsync(id, false, cancellationToken) is { } r ? r.ToDto() : FaErrors.RunNotFound(id);

    public Task<Result<DepreciationRunDto>> CreateAsync(CreateDepreciationRunRequest request, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<DepreciationRunDto>(async ct =>
        {
            await unitOfWork.LockAsync(ChangeLock, ct);
            if (await runs.AnyOpenAsync(ct) || await disposals.AnyOpenAsync(null, ct) || await adjustments.AnyOpenAsync(null, ct))
            {
                return FaErrors.RunPending;
            }

            var inService = await assets.ListInServiceAsync(request.Month, ct);
            if (await runs.LatestAsync(ct) is { } latest)
            {
                var next = latest.Month.AddMonths(1);
                var expected = request.Month < next ? next : FirstDue(inService, next, request.Month.AddMonths(-1));
                if (expected is { } month)
                {
                    return FaErrors.RunOutOfSequence(month);
                }
            }

            var created = DepreciationRun.Create(request.Month, inService, Decimals);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var run = created.Value;
            run.ApplyApprovalPolicy(approvals, DepreciationRun.RecordType, currentUser, clock.UtcNow);
            runs.Add(run);
            await unitOfWork.SaveChangesAsync(ct);
            var posted = await PostIfApprovedAsync(run, ct);
            return posted.IsFailure ? posted.Error : run.ToDto();
        }, cancellationToken);

    public Task<Result<DepreciationRunDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (run, ct) =>
        {
            var approved = run.Approve(currentUser, request?.Remarks, clock.UtcNow);
            return approved.IsFailure ? approved : await PostIfApprovedAsync(run, ct);
        }, cancellationToken);

    public Task<Result<DepreciationRunDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken) =>
        WithLockedAsync(id, async (run, ct) =>
        {
            var rejected = run.Reject(currentUser, request?.Remarks, clock.UtcNow);
            if (rejected.IsSuccess)
            {
                await unitOfWork.SaveChangesAsync(ct);
            }

            return rejected;
        }, cancellationToken);

    public async Task<Result<DepreciationRunDto>> PostAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await WithLockedAsync(id, (run, ct) =>
            run.ReadyToPost ? PostIfApprovedAsync(run, ct) : Task.FromResult<Result>(FaErrors.NotPostable(run.Number)), cancellationToken);
        return result is { IsSuccess: true, Value.PostingError: { } reason } ? FaErrors.PostingFailed(result.Value.Number, reason) : result;
    }

    /// <summary>The first month something is due; a month without (all written off, the next asset bought later) needs no run.</summary>
    private DateOnly? FirstDue(IReadOnlyList<FixedAsset> inService, DateOnly from, DateOnly through)
    {
        for (var month = from; month <= through; month = month.AddMonths(1))
        {
            if (inService.Any(a => a.Project(month, Decimals).Count > 0))
            {
                return month;
            }
        }

        return null;
    }

    private async Task<Result> PostIfApprovedAsync(DepreciationRun run, CancellationToken ct)
    {
        if (!run.ReadyToPost)
        {
            return Result.Success();
        }

        var ids = run.Lines.Select(l => l.AssetId).ToList();
        await unitOfWork.LockAsync<FixedAsset>(ids, ct);
        var byId = (await assets.GetManyAsync(ids, ct)).ToDictionary(a => a.Id);
        return await poster.PostAsync(run, DepreciationRun.RecordType, run.JournalDate, $"Depreciation {run.Month:yyyy-MM}", run.JournalLines(), () =>
        {
            foreach (var line in run.Lines)
            {
                var applied = byId.TryGetValue(line.AssetId, out var asset) ? asset.ApplyDepreciation(run.Month, line.Amount) : FaErrors.AssetNotFound(line.AssetId);
                if (applied.IsFailure)
                {
                    return applied;
                }
            }

            return Result.Success();
        }, ct);
    }

    private Task<Result<DepreciationRunDto>> WithLockedAsync(Guid id, Func<DepreciationRun, CancellationToken, Task<Result>> work, CancellationToken cancellationToken) =>
        unitOfWork.InTransactionAsync<DepreciationRunDto>(async ct =>
        {
            await unitOfWork.LockAsync<DepreciationRun>([id], ct);
            var run = await runs.GetAsync(id, true, ct);
            if (run is null)
            {
                return FaErrors.RunNotFound(id);
            }

            var done = await work(run, ct);
            return done.IsFailure ? done.Error : run.ToDto();
        }, cancellationToken);
}
