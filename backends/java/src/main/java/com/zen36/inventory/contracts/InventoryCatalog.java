package com.zen36.inventory.contracts;


import java.math.BigDecimal;
import java.util.Collection;
import java.util.List;

/**
 * Read-only look at items, warehouses and what they hold, so other modules can check codes and fill the lists in their forms for users who may not
 * see Inventory itself (IInventoryCatalog, IInventoryList and IStockOnHand in .NET).
 */
public interface InventoryCatalog {

    /** The items found; missing codes are simply absent. */
    List<ItemInfo> items(Collection<String> codes);

    /** Null when missing. */
    WarehouseInfo warehouse(String code);

    /** By code, those no longer in use included. */
    List<ItemInfo> allItems();

    List<WarehouseInfo> allWarehouses();

    /** Every active item, those without stock included (quantity 0), by code. */
    List<OnHandInfo> onHand(String warehouseCode);

    record ItemInfo(String code, String name, String unit, boolean isActive) { }

    record WarehouseInfo(String code, String name, boolean isActive) { }

    record OnHandInfo(String itemCode, String itemName, String unit, BigDecimal quantity) { }
}
