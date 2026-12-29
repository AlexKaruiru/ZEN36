package com.zen36.hr.domain;

public enum PayItemKind {
    /** Paid to the employee on top of basic (allowance, overtime). Dr expense. */
    Earning,
    /** Taken from the employee's pay (income tax, pension, loan). Cr liability. */
    Deduction,
    /** Paid by the employer on top of pay (employer pension, levy). Dr expense, Cr liability. */
    EmployerCost
}
