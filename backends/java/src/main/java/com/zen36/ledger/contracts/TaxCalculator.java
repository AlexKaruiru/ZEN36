package com.zen36.ledger.contracts;

import java.math.BigDecimal;

/** How other modules work out tax (ITaxService in .NET). */
public interface TaxCalculator {

    /** inclusive: the amount is gross; otherwise it is net. */
    TaxResult calculate(String taxCode, BigDecimal amount, boolean inclusive);

    /** net + tax = gross exactly. Post tax to the output account on sales, the input account on purchases. */
    record TaxResult(String taxCode, BigDecimal rate, BigDecimal net, BigDecimal tax, BigDecimal gross, String outputAccountCode, String inputAccountCode) { }
}
