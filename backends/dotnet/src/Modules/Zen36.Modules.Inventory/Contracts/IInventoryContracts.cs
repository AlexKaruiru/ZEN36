using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Contracts;

/// <summary>Read-only look at items and warehouses, so other modules (Procurement, Sales) can check codes.</summary>
public interface IInventoryCatalog
{
    /// <summary>The items found among <paramref name="codes"/>; missing codes are simply absent.</summary>
    Task<IReadOnlyList<InventoryItemInfo>> GetItemsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    Task<InventoryWarehouseInfo?> GetWarehouseAsync(string code, CancellationToken cancellationToken);
}

public sealed record InventoryItemInfo(string Code, string Name, string Unit, bool IsActive);

public sealed record InventoryWarehouseInfo(string Code, string Name, bool IsActive);

/// <summary>
/// How other modules bring stock in (Procurement: goods received). The receipt was approved in the calling module, so
/// it is created approved and posts at once (Dr item inventory account, Cr <see cref="ReceiveStockCommand.ContraAccountCode"/>).
/// Idempotent on <see cref="ReceiveStockCommand.SourceKey"/>: calling again returns the same receipt and retries its
/// posting if the ledger refused it before.
/// </summary>
public interface IStockReceiving
{
    Task<Result<StockReceived>> ReceiveAsync(ReceiveStockCommand command, CancellationToken cancellationToken);
}

/// <param name="SourceKey">Unique per source document, max 100, e.g. "proc:grn:&lt;id&gt;".</param>
/// <param name="ApprovedBy">Who approved it in the calling module.</param>
/// <param name="UnitCost">Base currency, net of recoverable tax.</param>
public sealed record ReceiveStockCommand(
    string SourceKey, string SourceModule, string ApprovedBy, DateOnly Date, string WarehouseCode, string ContraAccountCode, string Reference,
    IReadOnlyList<ReceiveStockLine> Lines);

public sealed record ReceiveStockLine(string ItemCode, decimal Quantity, decimal UnitCost);

/// <param name="PostingError">Why the ledger refused it (stock did not move); null once posted.</param>
public sealed record StockReceived(Guid DocumentId, string Number, bool Posted, string? PostingError);
