package com.zen36.desk.domain;

import com.zen36.sharedkernel.Weekday;
import java.time.Duration;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Collection;
import java.util.EnumMap;
import java.util.Iterator;
import java.util.Map;
import java.util.Set;
import java.util.stream.IntStream;

/** Counts only time in which people work. */
public final class WorkingCalendar {

    /** Further ahead nobody plans: a calendar without working time must not count for ever. */
    private static final int MAX_DAYS = 1500;

    private record Span(OffsetDateTime from, OffsetDateTime to) {
        Duration length() { return Duration.between(from, to); }
    }

    private final Map<Weekday, WorkingDay> days = new EnumMap<>(Weekday.class);
    private final Set<LocalDate> closed;
    private final ZoneOffset clock;

    public WorkingCalendar(Collection<WorkingDay> days, Collection<LocalDate> closed, ZoneOffset clock) {
        days.stream().filter(d -> d.getFromTime() != null && d.getToTime() != null).forEach(d -> this.days.put(d.getDay(), d));
        this.closed = Set.copyOf(closed);
        this.clock = clock;
    }

    public boolean hasHours() { return !days.isEmpty(); }

    /** The moment at which so much working time has passed. Falls on the end of a day, not on the start of the next. */
    public OffsetDateTime add(OffsetDateTime start, Duration work) {
        var left = work;
        for (var spans = spans(start); spans.hasNext(); ) {
            var span = spans.next();
            if (left.compareTo(span.length()) <= 0) {
                return span.from().plus(left);
            }
            left = left.minus(span.length());
        }
        return start.plus(work);
    }

    public Duration between(OffsetDateTime start, OffsetDateTime end) {
        var sum = Duration.ZERO;
        for (var spans = spans(start); spans.hasNext(); ) {
            var span = spans.next();
            if (!span.from().isBefore(end)) {
                break;
            }
            sum = sum.plus(Duration.between(span.from(), span.to().isBefore(end) ? span.to() : end));
        }
        return sum;
    }

    /** The first moment of a day there. */
    public OffsetDateTime startOf(LocalDate day) { return at(day, LocalTime.MIN); }

    private Iterator<Span> spans(OffsetDateTime start) {
        var first = start.withOffsetSameInstant(clock).toLocalDate();
        return IntStream.range(0, MAX_DAYS).mapToObj(first::plusDays).filter(day -> !closed.contains(day) && days.containsKey(Weekday.of(day))).map(day -> {
            var hours = days.get(Weekday.of(day));
            var from = at(day, hours.getFromTime());
            return new Span(from.isAfter(start) ? from : start, at(day, hours.getToTime()));
        }).filter(span -> span.to().isAfter(start)).iterator();
    }

    private OffsetDateTime at(LocalDate day, LocalTime time) { return day.atTime(time).atOffset(clock).withOffsetSameInstant(ZoneOffset.UTC); }
}
