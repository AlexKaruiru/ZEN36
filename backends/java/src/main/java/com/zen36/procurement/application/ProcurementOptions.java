package com.zen36.procurement.application;

/**
 * zen36.procurement.*, the same as "Procurement" in .NET.
 *
 * @param amountDecimals decimals order amounts are rounded to (2)
 * @param goodsReceivedNotInvoicedAccountCode liability account credited when stock is received and debited when the supplier invoice is matched;
 *     needed once orders have stock items
 */
public record ProcurementOptions(Integer amountDecimals, String goodsReceivedNotInvoicedAccountCode) {

    public ProcurementOptions {
        amountDecimals = amountDecimals == null ? 2 : amountDecimals;
    }
}
