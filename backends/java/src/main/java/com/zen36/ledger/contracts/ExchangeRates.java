package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;

/** Foreign amounts to the base currency (IExchangeRateService in .NET); other modules never read rates directly. */
public interface ExchangeRates {

    /** Latest approved rate on or before the date; the base currency converts at 1. Store rate and rateDate on the document. */
    Conversion toBase(String currencyCode, BigDecimal amount, LocalDate date);

    /** Its code, or null when none is set up (IBaseCurrency in .NET). */
    String baseCurrency();

    /** rateDate is null for the base currency. */
    record Conversion(String currencyCode, BigDecimal amount, String baseCurrencyCode, BigDecimal rate, LocalDate rateDate, BigDecimal baseAmount) { }
}
