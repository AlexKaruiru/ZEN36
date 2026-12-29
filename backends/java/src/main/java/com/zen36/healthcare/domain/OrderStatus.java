package com.zen36.healthcare.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum OrderStatus implements Numbered {
    Ordered, Resulted, Verified, Dispensed, Done, Cancelled;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<OrderStatus> {
        public Column() { super(values()); }
    }
}
