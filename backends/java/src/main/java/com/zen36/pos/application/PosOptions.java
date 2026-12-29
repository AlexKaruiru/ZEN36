package com.zen36.pos.application;

/**
 * zen36.pos.*, the same as "Pos" in .NET.
 *
 * @param revenueAccountCode income account for till sales, net of tax
 * @param costOfSalesAccountCode expense account debited when a shift's stock is issued at cost
 * @param cashOverShortAccountCode what was counted more or less than expected at cash-up
 */
public record PosOptions(String revenueAccountCode, String costOfSalesAccountCode, String cashOverShortAccountCode) { }
