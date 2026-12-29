package com.zen36.projects.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.ledger.contracts.Payables;
import com.zen36.sharedkernel.Numbered;

/** Where a cost came from: typed in, or sent by another module. */
public enum CostSource implements Numbered {
    Manual, Payables, Inventory, Payroll, Other;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<CostSource> {
        public Column() { super(values()); }
    }
}
