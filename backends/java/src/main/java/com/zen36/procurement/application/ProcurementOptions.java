package com.zen36.procurement.application;

/**
 * zen36.procurement.*, the same as "Procurement" in .NET.
 *
 * @param amountDecimals decimals order amounts are rounded to (2)
 * @param goodsReceivedNotInvoicedAccountCode liability account credited when stock is received and debited when the supplier invoice is matched;
 *     needed once orders have stock items
 * @param landedCostAccountCode liability account credited when landed cost is added to stock and debited by the bills of the carrier or agent;
 *     empty: the same as goodsReceivedNotInvoicedAccountCode
 * @param soldGoodsCostAccountCode expense account for the landed cost of goods that are gone, e.g. cost of sales; empty: each item's adjustment account
 */
public record ProcurementOptions(Integer amountDecimals, String goodsReceivedNotInvoicedAccountCode, String landedCostAccountCode, String soldGoodsCostAccountCode) {

    public ProcurementOptions {
        amountDecimals = amountDecimals == null ? 2 : amountDecimals;
    }
}
