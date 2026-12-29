package com.zen36.fixedassets.application;


/** zen36.fixed-assets.*: amountDecimals, decimals of the base currency for depreciation (2). Same as "FixedAssets" in .NET. */
public record FixedAssetsOptions(Integer amountDecimals) {

    public FixedAssetsOptions {
        amountDecimals = amountDecimals == null ? 2 : amountDecimals;
    }
}
