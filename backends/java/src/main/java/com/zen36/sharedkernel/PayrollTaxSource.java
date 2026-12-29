package com.zen36.sharedkernel;

import java.math.BigDecimal;

/** What approved payroll owes for a monthly tax. Provided by HR; Tax asks for it without needing HR, which a client may not have. */
public interface PayrollTaxSource {

    /** code: PAYE, NSSF, SHIF, AHL or NITA. Null: not a payroll tax, or nothing approved for that month. */
    BigDecimal owed(String code, int year, int month);
}
