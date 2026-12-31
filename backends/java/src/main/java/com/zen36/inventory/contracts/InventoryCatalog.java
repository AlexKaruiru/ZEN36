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

    /** Every active item, those without stock included (quantity 0), by code. What has expired is not counted. */
    List<OnHandInfo> onHand(String warehouseCode);

    /** How items are sold: all active ones, or only those among the codes. codes: null for all (IItemSelling in .NET). */
    List<SellingInfo> selling(Collection<String> codes);

    /** price: of one unit, tax included, in the base currency; null: no fixed price. barcodes: of one unit. */
    record SellingInfo(String itemCode, String groupCode, String groupName, BigDecimal price, String taxCode, List<String> barcodes, List<PackInfo> packs) { }

    /** quantity: units in one pack. price: of the whole pack, tax included; worked out from the unit price when it has none of its own. */
    record PackInfo(String name, BigDecimal quantity, BigDecimal price, List<String> barcodes) { }

    /** tracksBatches: receiving it needs batches. weight: of one unit, in kg; null: not known. */
    record ItemInfo(String code, String name, String unit, boolean isActive, boolean tracksBatches, BigDecimal weight) { }

    record WarehouseInfo(String code, String name, boolean isActive) { }

    record OnHandInfo(String itemCode, String itemName, String unit, BigDecimal quantity) { }
}
