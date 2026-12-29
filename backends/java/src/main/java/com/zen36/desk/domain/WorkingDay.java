package com.zen36.desk.domain;

import com.zen36.sharedkernel.Weekday;
import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalTime;

/** When people work on one day of the week. No times: they do not. */
@Entity
@Table(name = "working_days", schema = "desk")
public class WorkingDay extends AuditableEntity {

    @Enumerated(EnumType.STRING)
    @Column(name = "day", nullable = false, length = 10)
    private Weekday day;

    @Column(name = "from_time")
    private LocalTime fromTime;

    @Column(name = "to_time")
    private LocalTime toTime;

    protected WorkingDay() { }

    public void set(LocalTime from, LocalTime to) {
        if ((from == null) != (to == null) || from != null && !from.isBefore(to)) {
            throw DeskErrors.invalid(day + ": give both times, the end after the start, or neither.").toException();
        }
        fromTime = from;
        toTime = to;
    }

    public Weekday getDay() { return day; }

    public LocalTime getFromTime() { return fromTime; }

    public LocalTime getToTime() { return toTime; }
}
