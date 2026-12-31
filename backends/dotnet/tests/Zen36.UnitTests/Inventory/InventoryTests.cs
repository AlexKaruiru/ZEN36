using Microsoft.Extensions.Options;
using Zen36.Modules.Inventory;
using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Application.Interfaces;
using Zen36.Modules.Inventory.Application.Services;
using Zen36.Modules.Inventory.Application.Validators;
using Zen36.Modules.Inventory.Domain;
using Zen36.Modules.Ledger.Contracts;
using Zen36.SharedKernel;
using Zen36.SharedKernel.Auditing;

namespace Zen36.UnitTests.Inventory;

/// <summary>
/// Weighted average costing and the create → approve → post flow, with in-memory fakes.
/// Real locks, rollback, SQL and triggers need PostgreSQL (see TEST_LOG).
/// </summary>
public sealed class InventoryTests
{
    private static readonly DateOnly Day = new(2027, 3, 1);

    private readonly Store store = new();
    private readonly FakeLedger ledger = new();
    private readonly Policy policy = new();

    public InventoryTests()
    {
        store.Warehouses.Add(Warehouse.Create("main", "Main store").Value);
        store.Warehouses.Add(Warehouse.Create("shop", "Shop").Value);
        store.Items.Add(Item.Create("paper", "A4 paper", "ream", "1400", "5900", 10m).Value);
    }

    private StockService Stock => new(
        store, store, [], store, store, ledger, ledger, store, new User("checker"), new Clock(), policy, new Options(), new CreateStockDocumentRequestValidator(), new CreateArrivalRequestValidator());

    private static CreateStockDocumentRequest Doc(StockDocumentKind kind, decimal quantity, decimal? unitCost = null, string? contra = null, string? to = null, int day = 0) =>
        new(kind, Day.AddDays(day), "MAIN", to, contra, null, null, [new StockDocumentLineRequest("paper", quantity, unitCost)]);

    private async Task<StockDocumentDto> PostedAsync(CreateStockDocumentRequest request)
    {
        policy.Required = false;
        var result = await Stock.CreateAsync(request, CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        Assert.NotNull(result.Value.PostedAt);
        return result.Value;
    }

    private StockBalance Balance(string warehouse = "MAIN") =>
        store.Balances.Single(b => b.WarehouseId == store.Warehouses.Single(w => w.Code == warehouse).Id);

    [Fact]
    public async Task Receipts_average_the_cost_and_issues_take_it()
    {
        await PostedAsync(Doc(StockDocumentKind.Receipt, 10m, 3m, "2100"));
        await PostedAsync(Doc(StockDocumentKind.Receipt, 20m, 4.5m, "2100", day: 1));

        Assert.Equal(30m, Balance().Quantity);
        Assert.Equal(120m, Balance().Value); // 30 + 90 → average 4.00

        var issue = await PostedAsync(Doc(StockDocumentKind.Issue, 7m, contra: "6100", day: 2));

        Assert.Equal(28m, issue.TotalValue);
        Assert.Equal([("6100", 28m, 0m), ("1400", 0m, 28m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        Assert.Equal(23m, Balance().Quantity);
        Assert.Equal(92m, Balance().Value);
        Assert.Equal(3, store.Moves.Count);
        Assert.Equal(-7m, store.Moves[^1].Quantity);
        Assert.Equal(92m, store.Moves[^1].ValueAfter);
    }

    [Fact]
    public async Task Issuing_everything_takes_all_the_value_with_no_rounding_crumbs()
    {
        await PostedAsync(Doc(StockDocumentKind.Receipt, 3m, 3.3333m, "2100")); // value 10.00
        await PostedAsync(Doc(StockDocumentKind.Issue, 1m, contra: "6100"));     // 3.33

        var last = await PostedAsync(Doc(StockDocumentKind.Issue, 2m, contra: "6100"));

        Assert.Equal(6.67m, last.TotalValue);
        Assert.Equal(0m, Balance().Value);
    }

    [Fact]
    public async Task Short_stock_and_back_dating_are_refused_and_nothing_moves()
    {
        await PostedAsync(Doc(StockDocumentKind.Receipt, 5m, 2m, "2100", day: 5));

        var tooMuch = await Stock.CreateAsync(Doc(StockDocumentKind.Issue, 6m, contra: "6100", day: 5), CancellationToken.None);
        var backDated = await Stock.CreateAsync(Doc(StockDocumentKind.Issue, 1m, contra: "6100", day: 4), CancellationToken.None);

        Assert.Equal("inv.insufficient_stock", tooMuch.Error.Code);
        Assert.Equal("inv.back_dated", backDated.Error.Code);
        Assert.Equal(5m, Balance().Quantity);
        Assert.Single(ledger.Calls);
    }

    [Fact]
    public async Task Transfer_moves_value_at_average_cost_without_a_journal()
    {
        await PostedAsync(Doc(StockDocumentKind.Receipt, 10m, 2.5m, "2100"));

        var transfer = await PostedAsync(Doc(StockDocumentKind.Transfer, 4m, to: "SHOP"));

        Assert.Null(transfer.JournalId);
        Assert.Single(ledger.Calls); // only the receipt
        Assert.Equal((6m, 15m), (Balance().Quantity, Balance().Value));
        Assert.Equal((4m, 10m), (Balance("SHOP").Quantity, Balance("SHOP").Value));
    }

    [Fact]
    public async Task Goods_on_the_way_keep_the_value_they_left_with_and_what_is_missing_is_written_off()
    {
        await PostedAsync(Doc(StockDocumentKind.Receipt, 3m, 10m, "2100"));
        var cheap = await PostedAsync(Doc(StockDocumentKind.Transfer, 3m, to: "SHOP") with { Travels = true });
        await PostedAsync(Doc(StockDocumentKind.Receipt, 3m, 20m, "2100"));
        var dear = await PostedAsync(Doc(StockDocumentKind.Transfer, 3m, to: "SHOP") with { Travels = true });
        Assert.Equal(6m, Balance("IN-TRANSIT").Quantity);
        Assert.DoesNotContain(store.Balances, b => b.WarehouseId == store.Warehouses.Single(w => w.Code == "SHOP").Id);

        async Task<Result<StockDocumentDto>> Arrive(StockDocumentDto transfer, decimal quantity, decimal missing) =>
            await Stock.ArriveAsync(new CreateArrivalRequest(transfer.Id, Day, null, null, [new ArrivalLineRequest("paper", quantity, missing)]), CancellationToken.None);

        Assert.Equal(60m, (await Arrive(dear, 3m, 0m)).Value.TotalValue); // not the average of what is on the way
        Assert.Equal((3m, 60m), (Balance("SHOP").Quantity, Balance("SHOP").Value));

        var journals = ledger.Calls.Count;
        Assert.Null((await Arrive(cheap, 1m, 0m)).Value.JournalId);
        Assert.Equal("inv.arrival_too_much", (await Arrive(cheap, 1m, 2m)).Error.Code);
        Assert.Equal("inv.arrival_invalid", (await Arrive(cheap, 0m, 0m)).Error.Code);
        Assert.Equal(20m, (await Arrive(cheap, 1m, 1m)).Value.TotalValue);
        Assert.Equal(journals + 1, ledger.Calls.Count);
        Assert.Equal([("5900", 10m, 0m), ("1400", 0m, 10m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        Assert.Equal((0m, 0m), (Balance("IN-TRANSIT").Quantity, Balance("IN-TRANSIT").Value));
        Assert.Equal((5m, 80m), (Balance("SHOP").Quantity, Balance("SHOP").Value));
        Assert.Equal("inv.warehouse_is_transit", (await Stock.CreateAsync(Doc(StockDocumentKind.Transfer, 1m, to: "IN-TRANSIT"), CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task Count_books_shortage_and_surplus_to_the_adjustment_account()
    {
        await PostedAsync(Doc(StockDocumentKind.Receipt, 10m, 2m, "2100"));

        var shortage = await PostedAsync(Doc(StockDocumentKind.Count, 8m));
        Assert.Equal(-2m, shortage.Lines.Single().QuantityChange);
        Assert.Equal([("5900", 4m, 0m), ("1400", 0m, 4m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));

        var surplus = await PostedAsync(Doc(StockDocumentKind.Count, 11m));
        Assert.Equal(3m, surplus.Lines.Single().QuantityChange);
        Assert.Equal([("1400", 6m, 0m), ("5900", 0m, 6m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));

        var same = await PostedAsync(Doc(StockDocumentKind.Count, 11m));
        Assert.Null(same.JournalId);
        Assert.Equal((11m, 22m), (Balance().Quantity, Balance().Value));
    }

    [Fact]
    public async Task Found_stock_in_an_empty_warehouse_needs_a_unit_cost()
    {
        policy.Required = false;

        var noCost = await Stock.CreateAsync(Doc(StockDocumentKind.Count, 2m), CancellationToken.None);
        var withCost = await Stock.CreateAsync(Doc(StockDocumentKind.Count, 2m, 5m), CancellationToken.None);

        Assert.Equal("inv.count_cost_unknown", noCost.Error.Code);
        Assert.Equal(10m, withCost.Value.TotalValue);
    }

    [Fact]
    public async Task Pending_document_moves_stock_only_when_approved()
    {
        policy.Required = true;
        var created = (await Stock.CreateAsync(Doc(StockDocumentKind.Receipt, 4m, 5m, "2100"), CancellationToken.None)).Value;

        Assert.Equal(ApprovalStatus.Pending, created.Status);
        Assert.Empty(store.Balances);
        Assert.Equal("inv.not_postable", (await Stock.PostAsync(created.Id, CancellationToken.None)).Error.Code);

        var approved = await Stock.ApproveAsync(created.Id, null, CancellationToken.None);

        Assert.True(approved.IsSuccess);
        Assert.Equal($"inv:inv.receipt:{created.Id:N}", ledger.Calls.Single().IdempotencyKey);
        Assert.Equal(20m, Balance().Value);
    }

    [Fact]
    public async Task Ledger_refusal_keeps_stock_still_and_a_retry_posts_once()
    {
        policy.Required = false;
        ledger.Refuse = "Period 2027-03 is closed.";

        var created = await Stock.CreateAsync(Doc(StockDocumentKind.Receipt, 4m, 5m, "2100"), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal("Period 2027-03 is closed.", created.Value.PostingError);
        Assert.Empty(store.Balances);
        Assert.Equal("inv.posting_failed", (await Stock.PostAsync(created.Value.Id, CancellationToken.None)).Error.Code);

        ledger.Refuse = null;
        var retried = await Stock.PostAsync(created.Value.Id, CancellationToken.None);

        Assert.True(retried.IsSuccess);
        Assert.Null(retried.Value.PostingError);
        Assert.Equal(20m, Balance().Value);
        Assert.Single(ledger.Calls.Select(c => c.IdempotencyKey).Distinct());
        Assert.Equal("inv.not_postable", (await Stock.PostAsync(created.Value.Id, CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task Receiving_from_another_module_is_approved_there_and_idempotent_on_the_source_key()
    {
        policy.Required = true; // inv.receipt would need approval; a source-approved receipt does not
        ledger.Refuse = "Period 2027-03 is closed.";
        var command = new Zen36.Modules.Inventory.Contracts.ReceiveStockCommand(
            "proc:grn:abc", "proc", "buyer.one", Day, "main", "2150", "GRN-000001", [new("paper", 4m, 5m)]);

        var first = await Stock.ReceiveAsync(command, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.False(first.Value.Posted);
        Assert.Equal("Period 2027-03 is closed.", first.Value.PostingError);
        Assert.Equal(ApprovalStatus.Approved, store.Documents.Single().Status);
        Assert.Empty(store.Balances);

        ledger.Refuse = null;
        var again = await Stock.ReceiveAsync(command, CancellationToken.None);
        var third = await Stock.ReceiveAsync(command, CancellationToken.None);

        Assert.True(again.Value.Posted);
        Assert.Equal(first.Value.Number, third.Value.Number);
        Assert.Single(store.Documents);
        Assert.Equal(20m, Balance().Value);
        Assert.Equal([("1400", 20m, 0m), ("2150", 0m, 20m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
    }

    [Fact]
    public async Task Issuing_for_another_module_posts_at_cost_and_is_idempotent()
    {
        await Stock.ReceiveAsync(new Zen36.Modules.Inventory.Contracts.ReceiveStockCommand("proc:grn:1", "proc", "buyer", Day, "main", "2150", "GRN-1", [new("paper", 4m, 5m)]), CancellationToken.None);
        var command = new Zen36.Modules.Inventory.Contracts.IssueStockCommand("sales:dn:1", "sales", "seller", Day, "main", "6100", "DN-000001", [new("paper", 3m)]);

        var first = await Stock.IssueAsync(command, CancellationToken.None);
        var again = await Stock.IssueAsync(command, CancellationToken.None);

        Assert.True(first.Value.Posted);
        Assert.Equal(first.Value.Number, again.Value.Number);
        Assert.Equal(2, store.Documents.Count);
        Assert.Equal(5m, Balance().Value);
        Assert.Equal([("6100", 15m, 0m), ("1400", 0m, 15m)], ledger.Calls[^1].Lines.Select(l => (l.AccountCode, l.Debit, l.Credit)));
        Assert.Equal(InvErrors.SourceInvalid, (await Stock.IssueAsync(command with { SourceKey = "proc:grn:1" }, CancellationToken.None)).Error);
    }

    [Fact]
    public void Document_rules()
    {
        var main = Warehouse.Create("main", "Main").Value;
        var item = Item.Create("x", "X", "pcs", "1400", "5900", null).Value;

        StockDocument Make(StockDocumentKind kind, decimal qty, decimal? cost, string? contra, Warehouse? to = null) =>
            StockDocument.Create("N", kind, Day, main, to, contra, null, null, [new StockLineSpec(item, qty, cost)]).Error is { } e ? throw new InvalidOperationException(e.Code) : null!;

        Assert.Equal("inv.unit_cost_required", Assert.Throws<InvalidOperationException>(() => Make(StockDocumentKind.Receipt, 1m, null, "2100")).Message);
        Assert.Equal("inv.contra_account_required", Assert.Throws<InvalidOperationException>(() => Make(StockDocumentKind.Issue, 1m, null, null)).Message);
        Assert.Equal("inv.transfer_warehouses_invalid", Assert.Throws<InvalidOperationException>(() => Make(StockDocumentKind.Transfer, 1m, null, null, main)).Message);
        Assert.Equal("inv.quantity_invalid", Assert.Throws<InvalidOperationException>(() => Make(StockDocumentKind.Issue, 0m, null, "6100")).Message);
        Assert.Equal("inv.unit_cost_not_allowed", Assert.Throws<InvalidOperationException>(() => Make(StockDocumentKind.Issue, 1m, 2m, "6100")).Message);
        Assert.Equal(InvErrors.CodeInvalid, Item.Create("bad code", "X", "pcs", "1400", "5900", null).Error);
    }

    private sealed class FakeLedger : IPostingService, IChartOfAccounts
    {
        public string? Refuse { get; set; }

        public List<PostJournalCommand> Calls { get; } = [];

        private readonly Dictionary<string, Guid> journals = [];

        public Task<Result<PostedJournal>> PostAsync(PostJournalCommand command, CancellationToken cancellationToken)
        {
            Calls.Add(command);
            if (Refuse is not null)
            {
                return Task.FromResult<Result<PostedJournal>>(Error.Rule("ledger.refused", Refuse));
            }

            Assert.Equal(command.Lines.Sum(l => l.Debit), command.Lines.Sum(l => l.Credit));
            if (!journals.TryGetValue(command.IdempotencyKey!, out var id))
            {
                journals[command.IdempotencyKey!] = id = Guid.CreateVersion7();
            }

            return Task.FromResult<Result<PostedJournal>>(new PostedJournal(id, journals.Count));
        }

        public Task<Result<PostedJournal>> PostByRuleAsync(PostByRuleCommand command, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<LedgerAccountInfo>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<LedgerAccountInfo>>(codes.Select(c => new LedgerAccountInfo(c, c, c.StartsWith('6') ? "Expense" : "Liability", true)).ToList());
    }

    private sealed class Store : IWarehouseRepository, IItemRepository, IStockRepository, IStockQueries, IInvUnitOfWork
    {
        public Task<TakenCode?> FindTakenAsync(Guid itemId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken) => Task.FromResult<TakenCode?>(null);

        public Task<IReadOnlyList<ItemGroup>> ListGroupsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<ItemGroup>>([]);

        public Task<ItemGroup?> GetGroupAsync(string code, bool track, CancellationToken cancellationToken) => Task.FromResult<ItemGroup?>(null);

        public void Add(ItemGroup group) => throw new NotSupportedException();

        private readonly Dictionary<string, long> counters = [];

        public List<Warehouse> Warehouses { get; } = [];

        public List<Item> Items { get; } = [];

        public List<StockDocument> Documents { get; } = [];

        public List<StockBalance> Balances { get; } = [];

        public List<StockMove> Moves { get; } = [];

        Task<IReadOnlyList<Warehouse>> IWarehouseRepository.ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Warehouse>>(Warehouses);

        Task<Warehouse?> IWarehouseRepository.GetAsync(string code, bool track, CancellationToken cancellationToken) => Task.FromResult(Warehouses.SingleOrDefault(w => w.Code == code));

        public Task<Warehouse?> GetTransitAsync(CancellationToken cancellationToken) => Task.FromResult(Warehouses.SingleOrDefault(w => w.IsTransit));

        public Task<IReadOnlyList<StockDocument>> ListTravellingAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StockDocument>>(Documents.Where(d => d.Travels && d.IsPosted).ToList());

        Task<bool> IWarehouseRepository.HasStockAsync(Guid warehouseId, CancellationToken cancellationToken) => Task.FromResult(Balances.Any(b => b.WarehouseId == warehouseId && b.Quantity != 0));

        public void Add(Warehouse warehouse) => Warehouses.Add(warehouse);

        public Task<IReadOnlyList<Item>> ListAsync(bool includeInactive, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Item>>(Items);

        Task<Item?> IItemRepository.GetAsync(string code, bool track, CancellationToken cancellationToken) => Task.FromResult(Items.SingleOrDefault(i => i.Code == code));

        public Task<IReadOnlyList<Item>> GetByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Item>>(Items.Where(i => codes.Contains(i.Code)).ToList());

        public Task<IReadOnlyList<Item>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Item>>(Items.Where(i => ids.Contains(i.Id)).ToList());

        Task<bool> IItemRepository.HasStockAsync(Guid itemId, CancellationToken cancellationToken) => Task.FromResult(Balances.Any(b => b.ItemId == itemId && b.Quantity != 0));

        public void Add(Item item) => Items.Add(item);

        public Task<IReadOnlyList<StockDocument>> ListDocumentsAsync(StockDocumentKind? kind, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<StockDocument>>(Documents);

        public Task<StockDocument?> GetDocumentAsync(Guid id, bool track, CancellationToken cancellationToken) => Task.FromResult(Documents.SingleOrDefault(d => d.Id == id));

        public void Add(StockDocument document) => Documents.Add(document);

        public Task<StockDocument?> FindBySourceKeyAsync(string sourceKey, CancellationToken cancellationToken) =>
            Task.FromResult(Documents.SingleOrDefault(d => d.SourceKey == sourceKey));

        public Task<IReadOnlyList<StockBalance>> GetBalancesAsync(IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StockBalance>>(Balances.Where(b => itemIds.Contains(b.ItemId) && warehouseIds.Contains(b.WarehouseId)).ToList());

        public void Add(StockBalance balance) => Balances.Add(balance);

        public void Add(StockMove move) => Moves.Add(move);

        public Task<IReadOnlyList<StockBatch>> GetBatchesAsync(IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<string> codes, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StockBatch>>([]);

        public Task<IReadOnlyList<BatchBalance>> GetBatchBalancesAsync(IReadOnlyCollection<Guid> batchIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<BatchBalance>>([]);

        public Task<IReadOnlyList<StockDocument>> GetReversalsAsync(Guid documentId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StockDocument>>(Documents.Where(d => d.ReversesId == documentId).ToList());

        public void Add(StockBatch batch) => throw new NotSupportedException();

        public void Add(BatchBalance balance) => throw new NotSupportedException();

        public void Add(BatchMove move) => throw new NotSupportedException();

        public Task<IReadOnlyList<BatchOnHandDto>> BatchesAsync(string? itemCode, string? warehouseCode, DateOnly? until, bool includeZero, DateOnly today, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<BatchMoveDto>?> BatchMovesAsync(Guid itemId, string batch, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<StockBalanceDto>> BalancesAsync(string? itemCode, string? warehouseCode, bool includeZero, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<StockMoveDto>> MovesAsync(Guid itemId, string? warehouseCode, DateOnly? start, DateOnly? end, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<ReorderRowDto>> ReorderAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<Result<T>> InTransactionAsync<T>(Func<CancellationToken, Task<Result<T>>> work, CancellationToken cancellationToken) => work(cancellationToken);

        public Task<long> NextNumberAsync(string series, CancellationToken cancellationToken)
        {
            counters[series] = counters.GetValueOrDefault(series) + 1;
            return Task.FromResult(counters[series]);
        }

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
        public DateTimeOffset UtcNow => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Options : IOptionsMonitor<InventoryOptions>
    {
        public InventoryOptions CurrentValue { get; } = new();

        public InventoryOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<InventoryOptions, string?> listener) => null;
    }
}
