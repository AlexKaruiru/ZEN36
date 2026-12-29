package com.zen36.banking.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum AccessKind implements Numbered {
    Create, Change, Disable, Enable;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<AccessKind> {
        public Column() { super(values()); }
    }
}
