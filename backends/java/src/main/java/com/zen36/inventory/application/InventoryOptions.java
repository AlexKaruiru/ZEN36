package com.zen36.inventory.application;


/** zen36.inventory.*: amountDecimals, decimals stock values are rounded to (2, the base currency's). Same as "Inventory" in .NET. */
public record InventoryOptions(Integer amountDecimals) {

    public InventoryOptions {
        amountDecimals = amountDecimals == null ? 2 : amountDecimals;
    }
}
