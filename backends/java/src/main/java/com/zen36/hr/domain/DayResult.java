package com.zen36.hr.domain;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Duration;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;

/** leaveDays: of that day, 1 or a part. missingOut: clocked in and never out. */
public record DayResult(DayStatus status, OffsetDateTime firstIn, OffsetDateTime lastOut, BigDecimal hours, BigDecimal leaveDays, boolean missingOut) {

    /** keptFrom: the first day with any attendance, of anybody; null when there is none yet. */
    public record Rules(WorkCalendar calendar, LocalDate keptFrom, OffsetDateTime now, ZoneOffset wallClock, int lateAfterMinutes) { }

    /** One person's records: clockings and leave of any day, HR's note on this day or null. */
    public record Known(List<ClockEvent> events, List<LeaveRequest> leave, AttendanceNote note, boolean suspended) { }

    /** What a day was, from the clock, the leave, the calendar and what HR says (which wins). */
    public static DayResult of(Employee employee, LocalDate day, Known known, Rules rules) {
        var clocked = known.events().stream().filter(e -> e.getDay().equals(day) && e.getVoidedAt() == null).sorted(Comparator.comparing(ClockEvent::getAt)).toList();
        var onLeave = known.leave().stream().filter(l -> l.isGivenOn(day)).map(LeaveRequest::getPortion).reduce(BigDecimal.ZERO, BigDecimal::add).min(BigDecimal.ONE);
        var firstIn = clocked.stream().filter(ClockEvent::isIn).findFirst().map(ClockEvent::getAt).orElse(null);
        var lastOut = clocked.reversed().stream().filter(e -> !e.isIn()).findFirst().map(ClockEvent::getAt).orElse(null);
        var worked = Duration.ZERO;
        OffsetDateTime open = null;
        for (var e : clocked) {
            if (e.isIn()) {
                open = open == null ? e.getAt() : open;
            } else if (open != null) {
                worked = worked.plus(Duration.between(open, e.getAt()));
                open = null;
            }
        }
        var missingOut = open != null && Duration.between(open, rules.now()).compareTo(ClockEvent.LONGEST_SHIFT) > 0; // still at work is not a missing out
        var hours = rules.calendar().hoursOn(day);
        return new DayResult(status(employee, day, known, !clocked.isEmpty(), firstIn, onLeave, hours, rules), firstIn, lastOut,
            BigDecimal.valueOf(worked.toMillis()).divide(BigDecimal.valueOf(3_600_000), 2, RoundingMode.HALF_EVEN), hours == null ? BigDecimal.ZERO : onLeave, missingOut);
    }

    private static DayStatus status(Employee employee, LocalDate day, Known known, boolean clocked, OffsetDateTime firstIn, BigDecimal onLeave, WorkCalendar.Hours hours, Rules rules) {
        if (!employee.isEmployedOn(day)) {
            return DayStatus.NotEmployed;
        }
        if (known.note() != null) {
            return DayStatus.valueOf(known.note().getMark().name());
        }
        if (clocked) {
            var late = hours != null && onLeave.signum() == 0 && firstIn != null && firstIn.isAfter(day.atTime(hours.from()).atOffset(rules.wallClock()).plusMinutes(rules.lateAfterMinutes()));
            return late ? DayStatus.Late : DayStatus.Present;
        }
        if (hours == null) { // leave that counts all days covers rest days too, but nobody would have worked then
            return rules.calendar().holidayOn(day) == null ? DayStatus.RestDay : DayStatus.Holiday;
        }
        if (onLeave.compareTo(BigDecimal.ONE) == 0) {
            return DayStatus.OnLeave;
        }
        if (known.suspended()) {
            return DayStatus.Suspended;
        }
        if (!day.isBefore(rules.now().withOffsetSameInstant(rules.wallClock()).toLocalDate())) {
            return DayStatus.Expected;
        }
        return rules.keptFrom() == null || day.isBefore(rules.keptFrom()) ? DayStatus.NotKept : DayStatus.Absent;
    }
}
