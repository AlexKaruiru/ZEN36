namespace Zen36.Modules.Inventory.Contracts;

/// <summary>A module that promises stock before it leaves (Sales: approved orders) tells Inventory with this, so that what is still free can be shown.</summary>
public interface IStockReservations
{
    /// <summary>One row per item and warehouse, or several: they are added up.</summary>
    Task<IReadOnlyList<ReservedStock>> ListAsync(CancellationToken cancellationToken);
}

public sealed record ReservedStock(string ItemCode, string WarehouseCode, decimal Quantity);
