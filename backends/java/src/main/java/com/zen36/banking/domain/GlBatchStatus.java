package com.zen36.banking.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum GlBatchStatus implements Numbered {
    Imported, Posted;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<GlBatchStatus> {
        public Column() { super(values()); }
    }
}
