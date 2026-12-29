package com.zen36.hr.domain;

import com.zen36.sharedkernel.Weekday;
import java.time.LocalDate;
import java.time.LocalTime;
import java.util.List;
import java.util.Map;
import java.util.stream.Collectors;

/** Which days are working days, and from when to when. */
public final class WorkCalendar {

    public record Hours(LocalTime from, LocalTime to) { }

    private final Map<Weekday, Hours> days;
    private final List<Holiday> holidays;

    public WorkCalendar(List<WorkDay> days, List<Holiday> holidays) {
        this.days = days.stream().filter(d -> d.getFromTime() != null && d.getToTime() != null).collect(Collectors.toMap(WorkDay::getDay, d -> new Hours(d.getFromTime(), d.getToTime())));
        this.holidays = holidays;
    }

    /** Null when it is none. */
    public Holiday holidayOn(LocalDate day) { return holidays.stream().filter(h -> h.isOn(day)).findFirst().orElse(null); }

    /** Null on rest days and holidays. */
    public Hours hoursOn(LocalDate day) { return holidayOn(day) == null ? days.get(Weekday.of(day)) : null; }

    public int workingDays(LocalDate from, LocalDate to) { return (int) from.datesUntil(to.plusDays(1)).filter(d -> hoursOn(d) != null).count(); }
}
