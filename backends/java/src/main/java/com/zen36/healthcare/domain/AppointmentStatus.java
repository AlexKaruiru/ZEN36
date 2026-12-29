package com.zen36.healthcare.domain;

import com.zen36.infrastructure.persistence.NumberedConverter;
import com.zen36.sharedkernel.Numbered;

public enum AppointmentStatus implements Numbered {
    Booked, Arrived, Cancelled, NoShow;

    /** 1 for the first: how the database keeps it. */
    @Override
    public int number() { return ordinal() + 1; }

    public static class Column extends NumberedConverter<AppointmentStatus> {
        public Column() { super(values()); }
    }
}
