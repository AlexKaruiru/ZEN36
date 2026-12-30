package com.zen36.inventory.contracts;

import java.math.BigDecimal;
import java.util.List;

/**
 * A module that promises stock before it leaves (sales: approved orders) tells inventory with this, so that what is still free can be shown
 * (IStockReservations in .NET).
 */
public interface StockReservations {

    /** One row per item and warehouse, or several: they are added up. */
    List<Reserved> reserved();

    record Reserved(String itemCode, String warehouseCode, BigDecimal quantity) { }
}
