package com.zen36.education.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum AttendanceStatus implements Numbered {
    Present, Absent, Late, Excused;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<AttendanceStatus> {
        public Column() { super(values()); }
    }
}
