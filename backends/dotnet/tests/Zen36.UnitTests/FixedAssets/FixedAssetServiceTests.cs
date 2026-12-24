using Microsoft.Extensions.Options;
using Zen36.Modules.FixedAssets;
using Zen36.Modules.FixedAssets.Application.Dtos;
using Zen36.Modules.FixedAssets.Application.Interfaces;
using Zen36.Modules.FixedAssets.Application.Services;
using Zen36.Modules.FixedAssets.Application.Validators;
using Zen36.Modules.FixedAssets.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.FixedAssets;

/// <summary>
/// Service flow (approve → post → effects, ledger refusal and retry, run/disposal ordering) with in-memory fakes.
/// Real locking, transactions, rollback and SQL are not covered here: those need PostgreSQL (see TEST_LOG).
/// </summary>
public sealed class FixedAssetServiceTests
{
    private static readonly DateOnly Jan = new(2027, 1, 1);

    private readonly Store store = new();
    private readonly FakeLedger ledger = new();
    private readonly Policy policy = new();
    private readonly User user = new("checker");

    public FixedAssetServiceTests() =>
        store.Categories.Add(AssetCategory.Create("veh", "Vehicles", DepreciationMethod.StraightLine, 7, null, "1500", "1590", "6500", "7900").Value);

    private FaPoster Poster => new(ledger, store);

    private FixedAssetService Assets => new(
        store, store, store, store, ledger, Poster, store, user, new Clock(), policy, new Options(), new CreateAssetRequestValidator());

    private DepreciationService Depreciation => new(store, store, store, store, Poster, store, user, new Clock(), policy, new Options());

    private DisposalService Disposals => new(
        store, store, store, store, store, ledger, Poster, store, user, new Clock(), policy, new Options(), new CreateDisposalRequestValidator());

    private AdjustmentService Adjustments => new(
        store, store, store, store, store, ledger, Poster, store, new User("checker"), new Clock(), policy, new Options(), new CreateAdjustmentRequestValidator());

    private static CreateAssetRequest NewAsset() =>
        new("VEH", "Truck", null, null, null, new AssetTermsRequest(new DateOnly(2027, 1, 15), 1000m, 100m, "1010", null, 0m, null));

    private async Task<AssetDto> PostedAssetAsync()
    {
        policy.Required = false;
        var asset = (await Assets.CreateAsync(NewAsset(), CancellationToken.None)).Value;
        Assert.NotNull(asset.JournalId);
        return asset;
    }

    [Fact]
    public async Task Pending_asset_posts_only_when_approved_with_a_stable_key()
    {
        policy.Required = true;

        var created = await Assets.CreateAsync(NewAsset(), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal(ApprovalStatus.Pending, created.Value.Status);
        Assert.Null(created.Value.JournalId);
        Assert.Empty(ledger.Calls);
        Assert.Equal("fa.not_postable", (await Assets.PostAsync(created.Value.Id, CancellationToken.None)).Error.Code);

        var approved = await Assets.ApproveAsync(created.Value.Id, null, CancellationToken.None);

        Assert.True(approved.IsSuccess);
        var call = Assert.Single(ledger.Calls);
        Assert.Equal($"fa:fa.asset:{created.Value.Id:N}", call.IdempotencyKey);
        Assert.Equal("fa", call.SourceModule);
        Assert.Equal([("1500", 1000m, 0m), ("1010", 0m, 1000m)], call.Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        Assert.Equal(ledger.Journals[call.IdempotencyKey!], approved.Value.JournalId);
    }

    [Fact]
    public async Task Ledger_refusal_is_kept_and_a_retry_posts_with_the_same_key()
    {
        policy.Required = false;
        ledger.Refuse = "Period 2027-01 is closed.";

        var created = await Assets.CreateAsync(NewAsset(), CancellationToken.None);

        Assert.True(created.IsSuccess); // the asset is saved; the refusal is on it
        Assert.Equal("Period 2027-01 is closed.", created.Value.PostingError);
        Assert.Null(created.Value.JournalId);

        var stillRefused = await Assets.PostAsync(created.Value.Id, CancellationToken.None);
        Assert.Equal("fa.posting_failed", stillRefused.Error.Code);

        ledger.Refuse = null;
        var retried = await Assets.PostAsync(created.Value.Id, CancellationToken.None);

        Assert.True(retried.IsSuccess);
        Assert.NotNull(retried.Value.JournalId);
        Assert.Null(retried.Value.PostingError);
        Assert.Single(ledger.Calls.Select(c => c.IdempotencyKey).Distinct());
        Assert.Equal("fa.not_postable", (await Assets.PostAsync(created.Value.Id, CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task Rejected_asset_never_reaches_the_ledger()
    {
        policy.Required = true;
        var created = (await Assets.CreateAsync(NewAsset(), CancellationToken.None)).Value;

        Assert.True((await Assets.RejectAsync(created.Id, null, CancellationToken.None)).IsSuccess);

        Assert.Equal("fa.not_postable", (await Assets.PostAsync(created.Id, CancellationToken.None)).Error.Code);
        Assert.Empty(ledger.Calls);
    }

    [Fact]
    public async Task Depreciation_run_posts_and_moves_the_asset_then_runs_go_month_by_month()
    {
        var asset = await PostedAssetAsync();

        var run = await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None);

        Assert.True(run.IsSuccess);
        Assert.NotNull(run.Value.JournalId);
        Assert.Equal(128.57m, run.Value.Total);
        var moved = (await Assets.GetAsync(asset.Id, CancellationToken.None)).Value;
        Assert.Equal(128.57m, moved.AccumulatedDepreciation);
        Assert.Equal(Jan, moved.DepreciatedToMonth);

        var skipped = await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan.AddMonths(2)), CancellationToken.None);
        Assert.Equal("fa.run_out_of_sequence", skipped.Error.Code);
    }

    [Fact]
    public async Task Months_with_nothing_due_need_no_run()
    {
        var first = await PostedAssetAsync();
        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None)).IsSuccess);
        Assert.True((await Disposals.CreateAsync(new CreateDisposalRequest(first.Id, new DateOnly(2027, 2, 10), 0m, null, "Scrapped"), CancellationToken.None)).IsSuccess);
        var april = Jan.AddMonths(3);
        var bought = await Assets.CreateAsync(NewAsset() with { Terms = NewAsset().Terms with { AcquisitionDate = april, DepreciationStartMonth = april } }, CancellationToken.None);
        Assert.NotNull(bought.Value.JournalId);

        var late = await Depreciation.CreateAsync(new CreateDepreciationRunRequest(april.AddMonths(1)), CancellationToken.None);
        Assert.Equal(FaErrors.RunOutOfSequence(april), late.Error); // February and March have nothing due, April has
        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(april), CancellationToken.None)).IsSuccess);
        Assert.Equal("fa.run_out_of_sequence", (await Depreciation.CreateAsync(new CreateDepreciationRunRequest(april), CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task A_pending_run_blocks_disposals_and_the_next_run()
    {
        await PostedAssetAsync();
        policy.Required = true;
        var asset = store.Assets.Single();

        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None)).IsSuccess);

        var disposal = await Disposals.CreateAsync(new CreateDisposalRequest(asset.Id, new DateOnly(2027, 2, 10), 0m, null, "Scrapped"), CancellationToken.None);
        Assert.Equal(FaErrors.RunPending, disposal.Error);
        Assert.Equal(FaErrors.RunPending, (await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan.AddMonths(1)), CancellationToken.None)).Error);
        Assert.Equal(0m, asset.AccumulatedDepreciation); // nothing applied until the run posts
    }

    [Fact]
    public async Task A_pending_disposal_blocks_runs_and_a_second_disposal()
    {
        var asset = await PostedAssetAsync();
        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None)).IsSuccess);
        policy.Required = true;
        var request = new CreateDisposalRequest(asset.Id, new DateOnly(2027, 2, 10), 0m, null, "Scrapped");

        Assert.True((await Disposals.CreateAsync(request, CancellationToken.None)).IsSuccess);

        Assert.Equal("fa.disposal_open", (await Disposals.CreateAsync(request, CancellationToken.None)).Error.Code);
        Assert.Equal(FaErrors.RunPending, (await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan.AddMonths(1)), CancellationToken.None)).Error);
    }

    [Fact]
    public async Task Approved_disposal_posts_and_retires_the_asset()
    {
        var asset = await PostedAssetAsync();
        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None)).IsSuccess);
        policy.Required = true;
        var created = (await Disposals.CreateAsync(new CreateDisposalRequest(asset.Id, new DateOnly(2027, 2, 10), 900m, "1010", "Sold"), CancellationToken.None)).Value;
        Assert.Null(store.Assets.Single().DisposedOn);

        var approved = await Disposals.ApproveAsync(created.Id, null, CancellationToken.None);

        Assert.True(approved.IsSuccess);
        Assert.NotNull(approved.Value.JournalId);
        Assert.Equal(28.57m, approved.Value.GainOrLoss); // 900 proceeds - 871.43 net book value
        Assert.Equal(new DateOnly(2027, 2, 10), store.Assets.Single().DisposedOn);
        var lines = ledger.Calls[^1].Lines;
        Assert.Equal(lines.Sum(l => l.Debit), lines.Sum(l => l.Credit));
        Assert.Equal("fa.nothing_to_depreciate", (await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan.AddMonths(1)), CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task Addition_raises_cost_and_re_spreads_the_rest_over_the_remaining_life()
    {
        var asset = await PostedAssetAsync();
        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None)).IsSuccess); // 128.57

        var added = await Adjustments.CreateAsync(new CreateAdjustmentRequest(asset.Id, AdjustmentKind.Addition, Jan.AddMonths(1), 600m, "1010", "New engine"), CancellationToken.None);

        Assert.True(added.IsSuccess, added.IsFailure ? added.Error.Message : null);
        Assert.Equal([("1500", 600m, 0m), ("1010", 0m, 600m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        var rows = store.Assets.Single().Project(Jan.AddMonths(12), 2);
        Assert.Equal(6, rows.Count); // Feb..Jul, the life left
        Assert.All(rows.Take(5), r => Assert.Equal(228.57m, r.Charge)); // (1500 - 128.57) / 6
        Assert.Equal(228.58m, rows[^1].Charge);
        Assert.Equal(100m, rows[^1].NetBookValue);
    }

    [Fact]
    public async Task Impairment_writes_down_through_accumulated_depreciation_and_lowers_later_charges()
    {
        var asset = await PostedAssetAsync();
        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None)).IsSuccess);

        var tooMuch = await Adjustments.CreateAsync(new CreateAdjustmentRequest(asset.Id, AdjustmentKind.Impairment, Jan.AddMonths(1), 771.44m, "6900", "Damage"), CancellationToken.None);
        Assert.Equal("fa.adjustment_amount_invalid", tooMuch.Error.Code); // NBV 871.43 - residual 100 = 771.43 at most

        var impaired = await Adjustments.CreateAsync(new CreateAdjustmentRequest(asset.Id, AdjustmentKind.Impairment, Jan.AddMonths(1), 200m, "6900", "Damage"), CancellationToken.None);

        Assert.True(impaired.IsSuccess);
        Assert.Equal([("6900", 200m, 0m), ("1590", 0m, 200m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        Assert.Equal(671.43m, store.Assets.Single().NetBookValue);
        var run = await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan.AddMonths(1)), CancellationToken.None);
        Assert.Equal(95.24m, run.Value.Total); // (900 - 328.57) / 6
    }

    [Fact]
    public async Task Pending_adjustment_blocks_runs_and_disposals_and_revaluation_needs_an_equity_reserve()
    {
        var asset = await PostedAssetAsync();
        Assert.True((await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan), CancellationToken.None)).IsSuccess);
        policy.Required = true;

        var wrongAccount = await Adjustments.CreateAsync(new CreateAdjustmentRequest(asset.Id, AdjustmentKind.Revaluation, Jan.AddMonths(1), 300m, "1010", "Valuer"), CancellationToken.None);
        Assert.Equal("fa.account_wrong_type", wrongAccount.Error.Code);
        var depreciatedMonth = await Adjustments.CreateAsync(new CreateAdjustmentRequest(asset.Id, AdjustmentKind.Revaluation, Jan.AddDays(20), 300m, "3200", "Valuer"), CancellationToken.None);
        Assert.Equal("fa.adjustment_date_invalid", depreciatedMonth.Error.Code);

        var pending = await Adjustments.CreateAsync(new CreateAdjustmentRequest(asset.Id, AdjustmentKind.Revaluation, Jan.AddMonths(1), 300m, "3200", "Valuer"), CancellationToken.None);

        Assert.Equal(ApprovalStatus.Pending, pending.Value.Status);
        Assert.Equal(1000m, store.Assets.Single().Cost);
        Assert.Equal(FaErrors.RunPending, (await Depreciation.CreateAsync(new CreateDepreciationRunRequest(Jan.AddMonths(1)), CancellationToken.None)).Error);
        Assert.Equal("fa.adjustment_open", (await Disposals.CreateAsync(new CreateDisposalRequest(asset.Id, Jan.AddMonths(1), 0m, null, "Scrap"), CancellationToken.None)).Error.Code);

        Assert.True((await Adjustments.ApproveAsync(pending.Value.Id, null, CancellationToken.None)).IsSuccess);
        Assert.Equal(1300m, store.Assets.Single().Cost);
    }

    [Fact]
    public async Task Moves_between_locations_are_kept_as_history()
    {
        var asset = await PostedAssetAsync();

        Assert.True((await Assets.TransferAsync(asset.Id, new TransferAssetRequest(Jan.AddDays(3), "Nairobi HQ", "Issued to finance"), CancellationToken.None)).IsSuccess);
        Assert.Equal("fa.transfer_invalid", (await Assets.TransferAsync(asset.Id, new TransferAssetRequest(Jan.AddDays(4), "Nairobi HQ", null), CancellationToken.None)).Error.Code);
        Assert.True((await Assets.UpdateDetailsAsync(asset.Id, new UpdateAssetDetailsRequest("Truck", null, "Mombasa depot", null), CancellationToken.None)).IsSuccess);

        var history = (await Assets.TransfersAsync(asset.Id, CancellationToken.None)).Value;

        Assert.Equal([(null, "Nairobi HQ"), ("Nairobi HQ", "Mombasa depot")], history.Select(h => (h.FromLocation, h.ToLocation)));
        Assert.Equal("Mombasa depot", (await Assets.GetAsync(asset.Id, CancellationToken.None)).Value.Location);
    }

    private sealed class FakeLedger : IPostingService, IChartOfAccounts
    {
        public string? Refuse { get; set; }

        public List<PostJournalCommand> Calls { get; } = [];

        public Dictionary<string, Guid> Journals { get; } = [];

        public Task<Result<PostedJournal>> PostAsync(PostJournalCommand command, CancellationToken cancellationToken)
        {
            Calls.Add(command);
            if (Refuse is not null)
            {
                return Task.FromResult<Result<PostedJournal>>(Error.Rule("ledger.refused", Refuse));
            }

            Assert.Equal(command.Lines.Sum(l => l.Debit), command.Lines.Sum(l => l.Credit));
            if (!Journals.TryGetValue(command.IdempotencyKey!, out var id))
            {
                id = Guid.CreateVersion7();
                Journals[command.IdempotencyKey!] = id;
            }

            return Task.FromResult<Result<PostedJournal>>(new PostedJournal(id, Journals.Count));
        }

        public Task<Result<PostedJournal>> PostByRuleAsync(PostByRuleCommand command, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(codes.Select(c => new LedgerAccountInfo(c, c, c[0] switch { '3' => "Equity", '6' => "Expense", _ => "Asset" }, true)).ToList());
    }

    private sealed class Store : IAssetCategoryRepository, IFixedAssetRepository, IDepreciationRunRepository, IAssetDisposalRepository,
        IAssetAdjustmentRepository, IAssetTransferRepository, IFaDocumentNumbers, IFaUnitOfWork
    {
        public List<AssetAdjustment> Adjustments { get; } = [];

        public List<AssetTransfer> Transfers { get; } = [];

        Task<IReadOnlyList<AssetAdjustment>> IAssetAdjustmentRepository.ListAsync(Guid? assetId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AssetAdjustment>>(Adjustments);

        Task<AssetAdjustment?> IAssetAdjustmentRepository.GetAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Adjustments.SingleOrDefault(a => a.Id == id));

        Task<bool> IAssetAdjustmentRepository.AnyOpenAsync(Guid? assetId, CancellationToken cancellationToken) =>
            Task.FromResult(Adjustments.Any(a => a.IsOpen && (assetId is null || a.AssetId == assetId)));

        public void Add(AssetAdjustment adjustment) => Adjustments.Add(adjustment);

        Task<IReadOnlyList<AssetTransfer>> IAssetTransferRepository.ListAsync(Guid assetId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AssetTransfer>>(Transfers.Where(t => t.AssetId == assetId).ToList());

        public void Add(AssetTransfer transfer) => Transfers.Add(transfer);

        private readonly Dictionary<string, long> counters = [];

        public List<AssetCategory> Categories { get; } = [];

        public List<FixedAsset> Assets { get; } = [];

        public List<DepreciationRun> Runs { get; } = [];

        public List<AssetDisposal> Disposals { get; } = [];

        private static bool Open(FaDocument d) => d.Status != ApprovalStatus.Rejected && !d.IsPosted;

        Task<IReadOnlyList<AssetCategory>> IAssetCategoryRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<AssetCategory>>(Categories);

        public Task<AssetCategory?> GetAsync(string code, bool track, CancellationToken cancellationToken) =>
            Task.FromResult(Categories.SingleOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase)));

        public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken) => Task.FromResult(Categories.Any(c => c.Code == code));

        public void Add(AssetCategory category) => Categories.Add(category);

        public Task<IReadOnlyList<FixedAsset>> ListAsync(string? categoryCode, bool includeDisposed, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FixedAsset>>(Assets);

        Task<FixedAsset?> IFixedAssetRepository.GetAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Assets.SingleOrDefault(a => a.Id == id));

        public Task<IReadOnlyList<FixedAsset>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FixedAsset>>(Assets.Where(a => ids.Contains(a.Id)).ToList());

        public Task<IReadOnlyList<FixedAsset>> ListInServiceAsync(DateOnly month, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FixedAsset>>(Assets.Where(a => a.IsPosted && a.DisposedOn is null && a.DepreciationStartMonth <= month).ToList());

        public void Add(FixedAsset asset) => Assets.Add(asset);

        Task<IReadOnlyList<DepreciationRun>> IDepreciationRunRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<DepreciationRun>>(Runs);

        Task<DepreciationRun?> IDepreciationRunRepository.GetAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Runs.SingleOrDefault(r => r.Id == id));

        public Task<DepreciationRun?> LatestAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Runs.Where(r => r.Status != ApprovalStatus.Rejected).MaxBy(r => r.Month));

        public Task<bool> AnyOpenAsync(CancellationToken cancellationToken) => Task.FromResult(Runs.Any(Open));

        public void Add(DepreciationRun run) => Runs.Add(run);

        Task<IReadOnlyList<AssetDisposal>> IAssetDisposalRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<AssetDisposal>>(Disposals);

        Task<AssetDisposal?> IAssetDisposalRepository.GetAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Disposals.SingleOrDefault(d => d.Id == id));

        public Task<bool> AnyOpenAsync(Guid? assetId, CancellationToken cancellationToken) =>
            Task.FromResult(Disposals.Any(d => Open(d) && (assetId is null || d.AssetId == assetId)));

        public void Add(AssetDisposal disposal) => Disposals.Add(disposal);

        public Task<long> NextAsync(string series, CancellationToken cancellationToken)
        {
            counters[series] = counters.GetValueOrDefault(series) + 1;
            return Task.FromResult(counters[series]);
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken) => work(cancellationToken);

        public Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
            where TEntity : class => Task.CompletedTask;

        public Task LockAsync(string name, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class Policy : IApprovalPolicy
    {
        public bool Required { get; set; } = true;

        public bool IsRequired(string recordType) => Required;
    }

    private sealed class User(string name) : ICurrentUser
    {
        public string? UserName => name;

        public bool HasPermission(string permission) => true;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => new(2027, 2, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Options : IOptionsMonitor<FixedAssetsOptions>
    {
        public FixedAssetsOptions CurrentValue { get; } = new();

        public FixedAssetsOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<FixedAssetsOptions, string?> listener) => null;
    }
}
