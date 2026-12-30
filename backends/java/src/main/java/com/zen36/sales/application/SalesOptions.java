package com.zen36.sales.application;

/**
 * zen36.sales.*, the same as "Sales" in .NET.
 *
 * @param amountDecimals decimals order amounts are rounded to (2)
 * @param costOfSalesAccountCode expense account debited with the inventory cost of stock delivered; needed once orders have stock items
 * @param checkCredit stop an order that puts the customer over the credit limit, or whose customer pays too late; someone with the right may still allow it (true)
 * @param overdueDaysAllowed how many days an invoice may be late before the customer's next order is stopped (30)
 * @param reserveStock an approved order keeps its stock: orders approved later cannot be delivered from it (true)
 */
public record SalesOptions(Integer amountDecimals, String costOfSalesAccountCode, Boolean checkCredit, Integer overdueDaysAllowed, Boolean reserveStock) {

    public SalesOptions {
        amountDecimals = amountDecimals == null ? 2 : amountDecimals;
        checkCredit = checkCredit == null || checkCredit;
        overdueDaysAllowed = overdueDaysAllowed == null ? 30 : overdueDaysAllowed;
        reserveStock = reserveStock == null || reserveStock;
    }
}
