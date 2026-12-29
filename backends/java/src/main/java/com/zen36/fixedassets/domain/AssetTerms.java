package com.zen36.fixedassets.domain;


import java.math.BigDecimal;
import java.time.LocalDate;

/** Terms for a new asset, or for correcting one before it is posted. */
public record AssetTerms(LocalDate acquisitionDate, BigDecimal cost, BigDecimal residualValue, String fundingAccountCode, LocalDate depreciationStartMonth,
                         BigDecimal openingAccumulatedDepreciation, LocalDate depreciatedToMonth) { }
