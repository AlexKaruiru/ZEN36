package com.zen36.projects.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum TimeStatus implements Numbered {
    Draft, Submitted, Approved, Rejected;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<TimeStatus> {
        public Column() { super(values()); }
    }
}
