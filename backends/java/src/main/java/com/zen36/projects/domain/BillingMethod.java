package com.zen36.projects.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/** How the customer pays: not at all (internal), by milestones of a fixed price, or for time and costs. */
public enum BillingMethod implements Numbered {
    NonBillable, FixedPrice, TimeAndMaterials;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<BillingMethod> {
        public Column() { super(values()); }
    }
}
