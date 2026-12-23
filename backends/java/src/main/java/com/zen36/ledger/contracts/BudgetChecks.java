package com.zen36.ledger.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;

/** How other modules check budget before committing spend (IBudgetService in .NET). */
public interface BudgetChecks {

    /** Approved budget minus actual postings for one account; available may be negative (over budget). */
    Availability available(String budgetCode, String accountCode, LocalDate from, LocalDate to);

    record Availability(String budgetCode, String accountCode, LocalDate from, LocalDate to, BigDecimal budget, BigDecimal actual, BigDecimal available) { }
}
