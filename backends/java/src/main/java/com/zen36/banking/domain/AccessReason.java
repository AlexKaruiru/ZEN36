package com.zen36.banking.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

/** Why access changes: a new member of staff, a move (job, department, branch), a leaver, or a manual request. */
public enum AccessReason implements Numbered {
    Joiner, Mover, Leaver, Manual;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<AccessReason> {
        public Column() { super(values()); }
    }
}
