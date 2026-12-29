package com.zen36.sharedkernel;

import java.time.LocalDate;

/** As in .NET: the week starts with Sunday. */
public enum Weekday {
    Sunday, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday;

    public static Weekday of(LocalDate day) { return values()[day.getDayOfWeek().getValue() % 7]; }
}
