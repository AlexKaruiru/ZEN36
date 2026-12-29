package com.zen36.hr.domain;

import com.zen36.sharedkernel.Weekday;
import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalTime;

/** When staff work on one day of the week. No times: they do not. The seven rows come with the database. */
// Not yet: shifts and rosters (one week for everybody).
@Entity
@Table(name = "work_days", schema = "hr")
public class WorkDay extends AuditableEntity {

    @Enumerated(EnumType.STRING)
    @Column(name = "day", nullable = false, length = 10)
    private Weekday day;

    @Column(name = "from_time")
    private LocalTime fromTime;

    @Column(name = "to_time")
    private LocalTime toTime;

    protected WorkDay() { }

    public void set(LocalTime from, LocalTime to) {
        if ((from == null) != (to == null) || (from != null && !from.isBefore(to))) {
            throw HrErrors.invalid(day + ": give both times, the end after the start, or neither.").toException();
        }
        fromTime = from;
        toTime = to;
    }

    public Weekday getDay() { return day; }

    public LocalTime getFromTime() { return fromTime; }

    public LocalTime getToTime() { return toTime; }
}
