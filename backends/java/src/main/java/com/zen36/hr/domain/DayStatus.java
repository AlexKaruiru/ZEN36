package com.zen36.hr.domain;

public enum DayStatus {
    Present,
    Late,
    Absent,
    Excused,
    OnLeave,
    Holiday,
    RestDay,
    /** Today, not here yet; or a day still to come. */
    Expected,
    /** Before the first or after the last day of work here. */
    NotEmployed,
    /** A working day from before attendance was kept here: nobody was absent then. */
    NotKept,
    /** May not work: a Suspension. */
    Suspended
}
