package com.zen36.hr.domain;

/** What an item is for the authorities: the monthly returns are put together by it, whatever the item is called. */
public enum PayrollTax {
    /** Income tax (PAYE). */
    IncomeTax,
    /** State pension (NSSF). */
    Pension,
    /** State health insurance (SHIF). */
    Health,
    /** Affordable housing levy. */
    HousingLevy,
    /** Industrial training levy (NITA). */
    TrainingLevy
}
