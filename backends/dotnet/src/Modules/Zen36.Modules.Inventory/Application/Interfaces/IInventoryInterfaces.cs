using Zen36.Modules.Inventory.Application.Dtos;
using Zen36.Modules.Inventory.Domain;
using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Application.Interfaces;

public interface IWarehouseRepository
{
    Task<IReadOnlyList<Warehouse>> ListAsync(CancellationToken cancellationToken);

    Task<Warehouse?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    /// <summary>The one that holds goods on the way; null until the first transfer travels.</summary>
    Task<Warehouse?> GetTransitAsync(CancellationToken cancellationToken);

    Task<bool> HasStockAsync(Guid warehouseId, CancellationToken cancellationToken);

    void Add(Warehouse warehouse);
}

public interface IItemRepository
{
    Task<IReadOnlyList<Item>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<Item?> GetAsync(string code, bool track, CancellationToken cancellationToken);

    Task<IReadOnlyList<Item>> GetByCodesAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    Task<IReadOnlyList<Item>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<bool> HasStockAsync(Guid itemId, CancellationToken cancellationToken);

    void Add(Item item);

    /// <summary>The first of these codes that is a barcode or the code of another item.</summary>
    Task<TakenCode?> FindTakenAsync(Guid itemId, IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    Task<IReadOnlyList<ItemGroup>> ListGroupsAsync(CancellationToken cancellationToken);

    Task<ItemGroup?> GetGroupAsync(string code, bool track, CancellationToken cancellationToken);

    void Add(ItemGroup group);
}

public sealed record TakenCode(string Code, string ItemCode);

public interface IStockRepository
{
    Task<IReadOnlyList<StockDocument>> ListDocumentsAsync(StockDocumentKind? kind, CancellationToken cancellationToken);

    Task<StockDocument?> GetDocumentAsync(Guid id, bool track, CancellationToken cancellationToken);

    void Add(StockDocument document);

    Task<StockDocument?> FindBySourceKeyAsync(string sourceKey, CancellationToken cancellationToken);

    /// <summary>Tracked balances for the given item/warehouse pairs (missing pairs have no stock yet).</summary>
    Task<IReadOnlyList<StockBalance>> GetBalancesAsync(IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken);

    void Add(StockBalance balance);

    void Add(StockMove move);

    /// <summary>Tracked batches of these items: those with one of the codes and those with stock in one of the warehouses.</summary>
    Task<IReadOnlyList<StockBatch>> GetBatchesAsync(
        IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<string> codes, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<BatchBalance>> GetBatchBalancesAsync(IReadOnlyCollection<Guid> batchIds, IReadOnlyCollection<Guid> warehouseIds, CancellationToken cancellationToken);

    /// <summary>With their lines: transfers of which goods are still on the way, oldest first.</summary>
    Task<IReadOnlyList<StockDocument>> ListTravellingAsync(CancellationToken cancellationToken);

    /// <summary>With their lines: what already came back, went back or arrived of a document.</summary>
    Task<IReadOnlyList<StockDocument>> GetReversalsAsync(Guid documentId, CancellationToken cancellationToken);

    void Add(StockBatch batch);

    void Add(BatchBalance balance);

    void Add(BatchMove move);
}

public interface IStockQueries
{
    Task<IReadOnlyList<StockBalanceDto>> BalancesAsync(string? itemCode, string? warehouseCode, bool includeZero, CancellationToken cancellationToken);

    Task<IReadOnlyList<StockMoveDto>> MovesAsync(Guid itemId, string? warehouseCode, DateOnly? start, DateOnly? end, CancellationToken cancellationToken);

    /// <summary>What expires first at the top.</summary>
    /// <param name="until">Only what expires on this day or before; null: all.</param>
    Task<IReadOnlyList<BatchOnHandDto>> BatchesAsync(string? itemCode, string? warehouseCode, DateOnly? until, bool includeZero, DateOnly today, CancellationToken cancellationToken);

    /// <summary>Null when the item has no such batch.</summary>
    Task<IReadOnlyList<BatchMoveDto>?> BatchMovesAsync(Guid itemId, string batch, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReorderRowDto>> ReorderAsync(CancellationToken cancellationToken);
}

public interface IInvUnitOfWork : IRowImportUnit
{
    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Unique violation → false (and the change tracker is cleared).</summary>
    Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Next gap-free number in a series. Call inside a transaction.</summary>
    Task<long> NextNumberAsync(string series, CancellationToken cancellationToken);

    /// <summary>Row-locks (FOR UPDATE, in id order) until the transaction ends. Load the rows after locking.</summary>
    Task LockAsync<TEntity>(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
        where TEntity : class;

    /// <summary>Serialises work that must not overlap (stock posting) until the transaction ends.</summary>
    Task LockAsync(string name, CancellationToken cancellationToken);
}

public interface IInventorySetupService
{
    /// <summary>Active GL accounts to choose from: storekeepers may not see the ledger itself.</summary>
    Task<IReadOnlyList<ItemTaxCodeDto>> ListTaxCodesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<StockAccountDto>> ListAccountsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<WarehouseDto>> ListWarehousesAsync(CancellationToken cancellationToken);

    Task<Result<WarehouseDto>> GetWarehouseAsync(string code, CancellationToken cancellationToken);

    Task<Result<WarehouseDto>> CreateWarehouseAsync(CreateWarehouseRequest request, CancellationToken cancellationToken);

    Task<Result<WarehouseDto>> UpdateWarehouseAsync(string code, UpdateWarehouseRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ItemDto>> ListItemsAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<Result<ItemDto>> GetItemAsync(string code, CancellationToken cancellationToken);

    Task<Result<ItemDto>> CreateItemAsync(CreateItemRequest request, CancellationToken cancellationToken);

    Task<Result<ImportResult>> ImportItemsAsync(ImportRequest<CreateItemRequest> request, CancellationToken cancellationToken);

    Task<Result<ItemDto>> SetSellingAsync(string code, ItemSellingRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ItemGroupDto>> ListGroupsAsync(CancellationToken cancellationToken);

    Task<Result<ItemGroupDto>> CreateGroupAsync(CreateItemGroupRequest request, CancellationToken cancellationToken);

    Task<Result<ItemGroupDto>> UpdateGroupAsync(string code, UpdateItemGroupRequest request, CancellationToken cancellationToken);

    Task<Result<ItemDto>> UpdateItemAsync(string code, UpdateItemRequest request, CancellationToken cancellationToken);
}

public interface IStockService
{
    Task<IReadOnlyList<StockDocumentDto>> ListAsync(StockDocumentKind? kind, CancellationToken cancellationToken);

    Task<Result<StockDocumentDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<StockDocumentDto>> CreateAsync(CreateStockDocumentRequest request, CancellationToken cancellationToken);

    Task<Result<StockDocumentDto>> CorrectAsync(Guid id, CreateStockDocumentRequest request, CancellationToken cancellationToken);

    Task<Result<StockDocumentDto>> ArriveAsync(CreateArrivalRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<OnTheWayDto>> OnTheWayAsync(CancellationToken cancellationToken);

    Task<Result<OnTheWayDto>> OnTheWayAsync(Guid transferId, CancellationToken cancellationToken);

    Task<Result<StockDocumentDto>> ApproveAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<StockDocumentDto>> RejectAsync(Guid id, ApprovalDecisionRequest? request, CancellationToken cancellationToken);

    Task<Result<StockDocumentDto>> PostAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<StockBalanceDto>> BalancesAsync(string? itemCode, string? warehouseCode, bool includeZero, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<StockMoveDto>>> MovesAsync(string itemCode, string? warehouseCode, DateOnly? start, DateOnly? end, CancellationToken cancellationToken);

    Task<IReadOnlyList<BatchOnHandDto>> BatchesAsync(string? itemCode, string? warehouseCode, int? expiringInDays, bool includeZero, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<BatchMoveDto>>> BatchMovesAsync(string itemCode, string batch, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReorderRowDto>> ReorderAsync(CancellationToken cancellationToken);
}
