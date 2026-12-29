package com.zen36.hr.domain;

public enum PayBasis {
    Basic,
    /** Basic plus all earnings. */
    Gross,
    /** Basic plus taxable earnings, less deductions that reduce taxable pay. */
    Taxable
}
