package com.zen36.hr.domain;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.stream.Stream;

/** left: after what is taken and what waits for approval; null: no limit. */
public record LeaveBalance(LeaveType type, BigDecimal entitled, BigDecimal adjusted, BigDecimal taken, BigDecimal waiting, BigDecimal left) {

    /** Of one employee: adjustments and requests are that person's, of any type and year. */
    public static LeaveBalance of(LeaveType type, LocalDate hired, int year, List<LeaveAdjustment> adjustments, List<LeaveRequest> requests) {
        var mine = requests.stream().filter(r -> r.getTypeId().equals(type.getId()) && r.getFromDate().getYear() == year).toList();
        var entitled = type.entitled(hired, year);
        var adjusted = sum(adjustments.stream().filter(a -> a.getTypeId().equals(type.getId()) && a.getYear() == year).map(LeaveAdjustment::getDays));
        var taken = sum(mine.stream().filter(LeaveRequest::isGiven).map(LeaveRequest::getDays));
        var waiting = sum(mine.stream().filter(r -> r.counts() && !r.isGiven()).map(LeaveRequest::getDays));
        return new LeaveBalance(type, entitled, adjusted, taken, waiting, entitled == null ? null : entitled.add(adjusted).subtract(taken).subtract(waiting));
    }

    private static BigDecimal sum(Stream<BigDecimal> days) { return days.reduce(BigDecimal.ZERO, BigDecimal::add); }
}
