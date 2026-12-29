package com.zen36.sales.application;

/**
 * zen36.sales.*, the same as "Sales" in .NET.
 *
 * @param amountDecimals decimals order amounts are rounded to (2)
 * @param costOfSalesAccountCode expense account debited with the inventory cost of stock delivered; needed once orders have stock items
 */
public record SalesOptions(Integer amountDecimals, String costOfSalesAccountCode) {

    public SalesOptions {
        amountDecimals = amountDecimals == null ? 2 : amountDecimals;
    }
}
