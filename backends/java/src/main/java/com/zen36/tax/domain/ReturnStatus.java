package com.zen36.tax.domain;


import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/** Draft: figures can still be worked out again. */
public enum ReturnStatus implements Numbered {
    Draft, Filed, Paid;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<ReturnStatus> {
        public Column() { super(values()); }
    }
}
