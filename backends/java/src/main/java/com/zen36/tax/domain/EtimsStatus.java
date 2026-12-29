package com.zen36.tax.domain;


import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/** Where an invoice stands on its way to the tax authority. */
public enum EtimsStatus implements Numbered {
    Pending, Sent, Failed;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<EtimsStatus> {
        public Column() { super(values()); }
    }
}
