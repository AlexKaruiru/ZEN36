using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Contracts;

/// <summary>Read-only look at items and warehouses, so other modules (Procurement, Sales) can check codes.</summary>
public interface IInventoryCatalog
{
    /// <summary>The items found among <paramref name="codes"/>; missing codes are simply absent.</summary>
    Task<IReadOnlyList<InventoryItemInfo>> GetItemsAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);

    Task<InventoryWarehouseInfo?> GetWarehouseAsync(string code, CancellationToken cancellationToken);
}

/// <summary>The items and warehouses to choose from in another module's forms: names only, for users who may not see Inventory itself.</summary>
public interface IInventoryList
{
    /// <summary>By code, those no longer in use included.</summary>
    Task<IReadOnlyList<InventoryItemInfo>> ListItemsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<InventoryWarehouseInfo>> ListWarehousesAsync(CancellationToken cancellationToken);
}

/// <summary>What one warehouse holds, for modules that sell from it (POS) to users who may not see Inventory itself.</summary>
public interface IStockOnHand
{
    /// <summary>Every active item, those without stock included (quantity 0), by code. What has expired is not counted.</summary>
    Task<IReadOnlyList<StockOnHandInfo>> ListAsync(string warehouseCode, CancellationToken cancellationToken);
}

/// <summary>How items are sold: price, tax, barcodes and packs, for modules that sell to users who may not see Inventory itself.</summary>
public interface IItemSelling
{
    /// <summary>All active items, or only those among <paramref name="codes"/>.</summary>
    Task<IReadOnlyList<ItemSellingInfo>> ListAsync(IReadOnlyCollection<string>? codes, CancellationToken cancellationToken);
}

/// <param name="Price">Of one unit, tax included, in the base currency; null: no fixed price.</param>
/// <param name="Barcodes">Of one unit.</param>
public sealed record ItemSellingInfo(string ItemCode, string? GroupCode, string? GroupName, decimal? Price, string? TaxCode, IReadOnlyList<string> Barcodes, IReadOnlyList<ItemPackInfo> Packs);

/// <param name="Quantity">Units in one pack.</param>
/// <param name="Price">Of the whole pack, tax included; worked out from the unit price when it has none of its own.</param>
public sealed record ItemPackInfo(string Name, decimal Quantity, decimal? Price, IReadOnlyList<string> Barcodes);

public sealed record StockOnHandInfo(string ItemCode, string ItemName, string Unit, decimal Quantity);

/// <param name="TracksBatches">Receiving it needs batches.</param>
/// <param name="Weight">Of one unit, in kg; null: not known.</param>
public sealed record InventoryItemInfo(string Code, string Name, string Unit, bool IsActive, bool TracksBatches = false, decimal? Weight = null);

public sealed record InventoryWarehouseInfo(string Code, string Name, bool IsActive);

/// <summary>
/// How other modules bring stock in (Procurement: goods received). The receipt was approved in the calling module, so
/// it is created approved and posts at once (Dr item inventory account, Cr <see cref="ReceiveStockCommand.ContraAccountCode"/>).
/// Idempotent on <see cref="ReceiveStockCommand.SourceKey"/>: calling again returns the same receipt and retries its
/// posting if the ledger refused it before.
/// </summary>
public interface IStockReceiving
{
    /// <summary>Whether these lines can be received, before the calling module lets someone approve them: batches given where needed, dates that fit.</summary>
    Task<Result> CheckAsync(DateOnly date, IReadOnlyList<ReceiveStockLine> lines, CancellationToken cancellationToken);

    Task<Result<StockReceived>> ReceiveAsync(ReceiveStockCommand command, CancellationToken cancellationToken);
}

/// <param name="SourceKey">Unique per source document, max 100, e.g. "proc:grn:&lt;id&gt;".</param>
/// <param name="ApprovedBy">Who approved it in the calling module.</param>
/// <param name="UnitCost">Base currency, net of recoverable tax.</param>
/// <param name="Party">Name of the supplier, kept for recalls.</param>
public sealed record ReceiveStockCommand(
    string SourceKey, string SourceModule, string ApprovedBy, DateOnly Date, string WarehouseCode, string ContraAccountCode, string Reference,
    IReadOnlyList<ReceiveStockLine> Lines, string? Party = null);

/// <param name="Batches">For items kept in batches, together the quantity.</param>
public sealed record ReceiveStockLine(string ItemCode, decimal Quantity, decimal UnitCost, IReadOnlyList<ReceivedBatch>? Batches = null);

/// <param name="ExpiryDate">Last day it may be used or sold; null: it does not expire.</param>
public sealed record ReceivedBatch(string Code, DateOnly? ExpiryDate, decimal Quantity);

/// <param name="PostingError">Why the ledger refused it (stock did not move); null once posted.</param>
/// <param name="Value">Value moved; null until posted.</param>
public sealed record StockReceived(Guid DocumentId, string Number, bool Posted, string? PostingError, decimal? Value = null);

/// <summary>
/// How other modules make goods in stock dearer (Procurement: freight, duty and clearing of goods received earlier). No quantity moves. Of the costs
/// of N units, what is still in the warehouse takes its part (Dr item inventory account); the rest was for goods that are gone (Dr
/// <see cref="AddStockCostsCommand.SoldAccountCode"/>). Cr the contra account. Idempotent on the source key like the others.
/// </summary>
public interface IStockCosting
{
    /// <summary><see cref="StockReceived.Value"/> is what the stock became dearer by.</summary>
    Task<Result<StockReceived>> AddCostsAsync(AddStockCostsCommand command, CancellationToken cancellationToken);
}

/// <param name="SoldAccountCode">For goods that are gone; null: each item's adjustment account.</param>
public sealed record AddStockCostsCommand(
    string SourceKey, string SourceModule, string ApprovedBy, DateOnly Date, string WarehouseCode, string ContraAccountCode, string? SoldAccountCode, string Reference,
    IReadOnlyList<AddStockCostLine> Lines);

/// <param name="Quantity">Units the costs were made for.</param>
/// <param name="Amount">Base currency, for all of them.</param>
public sealed record AddStockCostLine(string ItemCode, decimal Quantity, decimal Amount);

/// <summary>
/// How other modules take stock out (Sales: deliveries). Like <see cref="IStockReceiving"/>: created approved, posts at
/// once at the item's cost (Dr <see cref="IssueStockCommand.ContraAccountCode"/>, e.g. cost of sales, Cr item inventory
/// account), idempotent on the source key. Of items kept in batches, what expires first goes, never what has expired. Not enough stock is a posting refusal, kept in PostingError.
/// </summary>
public interface IStockIssuing
{
    Task<Result<StockReceived>> IssueAsync(IssueStockCommand command, CancellationToken cancellationToken);
}

/// <summary>
/// How other modules put back what they took out (Sales: goods returned), at the cost it left with, into the warehouse it came from
/// (Dr item inventory account, Cr <see cref="TakeBackStockCommand.ContraAccountCode"/>). Idempotent on the source key like the others.
/// The caller sees to it that no more comes back than went out.
/// </summary>
public interface IStockTakeBack
{
    Task<Result<StockReceived>> TakeBackAsync(TakeBackStockCommand command, CancellationToken cancellationToken);
}

/// <summary>
/// How other modules send back what they brought in (Procurement: goods returned to a supplier), out of the warehouse it went into. It leaves
/// at today's average cost, but <see cref="SendBackStockCommand.ContraAccountCode"/> is debited with what the receipt credited it with; the
/// difference goes to the item's adjustment account. Idempotent on the source key; not enough stock is refused. The caller sees to it that no
/// more goes back than came in.
/// </summary>
public interface IStockSendBack
{
    Task<Result<StockReceived>> SendBackAsync(SendBackStockCommand command, CancellationToken cancellationToken);
}

/// <param name="ReceiptSourceKey">The source key the stock was brought in with.</param>
public sealed record SendBackStockCommand(
    string SourceKey, string ReceiptSourceKey, string SourceModule, string ApprovedBy, DateOnly Date, string ContraAccountCode, string Reference,
    IReadOnlyList<IssueStockLine> Lines);

/// <param name="IssueSourceKey">The source key the stock was taken out with.</param>
public sealed record TakeBackStockCommand(
    string SourceKey, string IssueSourceKey, string SourceModule, string ApprovedBy, DateOnly Date, string ContraAccountCode, string Reference,
    IReadOnlyList<IssueStockLine> Lines);

/// <param name="SourceKey">Unique per source document, max 100, e.g. "sales:dn:&lt;id&gt;".</param>
/// <param name="Party">Name of the customer, kept for recalls.</param>
public sealed record IssueStockCommand(
    string SourceKey, string SourceModule, string ApprovedBy, DateOnly Date, string WarehouseCode, string ContraAccountCode, string Reference,
    IReadOnlyList<IssueStockLine> Lines, string? Party = null);

public sealed record IssueStockLine(string ItemCode, decimal Quantity);
