package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.util.List;

/** How other modules work out tax (ITaxService in .NET). */
public interface TaxCalculator {

    /** inclusive: the amount is gross; otherwise it is net. */
    TaxResult calculate(String taxCode, BigDecimal amount, boolean inclusive);

    /** Approved and active codes only: those a document may use today (ITaxCodeList in .NET). */
    List<TaxCodeInfo> usable();

    /** rate: percent, e.g. 16; forSales and forPurchases: it has an account for that side. */
    record TaxCodeInfo(String code, String name, BigDecimal rate, boolean forSales, boolean forPurchases) { }

    /** net + tax = gross exactly. Post tax to the output account on sales, the input account on purchases. */
    record TaxResult(String taxCode, BigDecimal rate, BigDecimal net, BigDecimal tax, BigDecimal gross, String outputAccountCode, String inputAccountCode) { }
}
