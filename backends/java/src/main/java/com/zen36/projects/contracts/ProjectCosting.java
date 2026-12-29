package com.zen36.projects.contracts;

import java.math.BigDecimal;
import java.time.LocalDate;

/**
 * For other modules (supplier bills, stock issues, payroll) to book a cost to a project task (IProjectCosting in .NET). sourceKey is unique per source document
 * line: sending the same key twice records the cost once.
 */
public interface ProjectCosting {

    void recordCost(Cost cost);

    /** type: Material, Expense, Subcontract, Labour or Other; source: Payables, Inventory, Payroll or Other. */
    record Cost(String projectCode, String taskCode, LocalDate date, String type, String description, BigDecimal amount, boolean billable, String source, String sourceKey) { }
}
