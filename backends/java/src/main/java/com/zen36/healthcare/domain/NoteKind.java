package com.zen36.healthcare.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum NoteKind implements Numbered {
    Complaint, History, Examination, Plan, Progress, Discharge;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<NoteKind> {
        public Column() { super(values()); }
    }
}
