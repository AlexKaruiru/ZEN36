package com.zen36.hr.application;

import com.zen36.hr.domain.ClockMethod;
import com.zen36.sharedkernel.BusinessTime;
import java.time.Duration;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.EnumMap;
import java.util.List;
import java.util.Map;

/**
 * zen36.hr.*, the same as "Hr" in .NET.
 *
 * @param amountDecimals decimals pay amounts are rounded to, per item (2)
 * @param salariesExpenseAccountCode expense account debited with basic salaries
 * @param netPayAccountCode liability account credited with net pay until it is paid out
 * @param utcOffset settings file only: how far the clock on the wall is ahead of UTC; not set: that of the company's time zone
 * @param lateAfterMinutes in so many minutes after the start of the day is not late yet (10)
 * @param payOnlyDaysEmployed who starts or leaves during a month is paid the working days they were employed (true)
 * @param deductUnpaidLeave leave of an unpaid kind lowers the pay of its month (true)
 * @param deductAbsence so do working days without clocking in, leave or an excuse; only where everybody clocks in (false)
 * @param holdPayOnNotice what a new notice starts with: pay waits for clearance; HR decides per person (false)
 * @param notReturnedAccountCode income account for what is taken from final pay because it was not given back
 * @param limitDeductions what was not given back is only taken until all deductions reach two thirds of the pay (true)
 * @param clockWith the ways of clocking in and out this client uses
 */
// Not yet: countries with summer time, clients in more than one time zone.
public record HrOptions(Integer amountDecimals, String salariesExpenseAccountCode, String netPayAccountCode, Duration utcOffset, Integer lateAfterMinutes, Boolean payOnlyDaysEmployed,
                        Boolean deductUnpaidLeave, Boolean deductAbsence, Boolean holdPayOnNotice, String notReturnedAccountCode, Boolean limitDeductions, ClockWith clockWith) {

    public HrOptions {
        amountDecimals = amountDecimals == null ? 2 : amountDecimals;
        utcOffset = utcOffset == null ? Duration.ofSeconds(BusinessTime.local(OffsetDateTime.now()).getOffset().getTotalSeconds()) : utcOffset;
        lateAfterMinutes = lateAfterMinutes == null ? 10 : lateAfterMinutes;
        payOnlyDaysEmployed = payOnlyDaysEmployed == null || payOnlyDaysEmployed;
        deductUnpaidLeave = deductUnpaidLeave == null || deductUnpaidLeave;
        deductAbsence = deductAbsence != null && deductAbsence;
        holdPayOnNotice = holdPayOnNotice != null && holdPayOnNotice;
        limitDeductions = limitDeductions == null || limitDeductions;
        clockWith = clockWith == null ? new ClockWith(null, null, null, null, null, null, null, null) : clockWith;
    }

    /** Scan, at a place and remote are on when nothing is said. */
    public record ClockWith(Boolean scan, Boolean atPlace, Boolean remote, Boolean app, Boolean pin, Boolean biometric, Boolean card, Boolean ussd) {

        public ClockWith {
            scan = scan == null || scan;
            atPlace = atPlace == null || atPlace;
            remote = remote == null || remote;
        }

        List<ClockMethod> enabled() {
            var ways = new EnumMap<ClockMethod, Boolean>(ClockMethod.class);
            ways.put(ClockMethod.Scan, scan);
            ways.put(ClockMethod.AtPlace, atPlace);
            ways.put(ClockMethod.Remote, remote);
            ways.put(ClockMethod.App, app);
            ways.put(ClockMethod.Pin, pin);
            ways.put(ClockMethod.Biometric, biometric);
            ways.put(ClockMethod.Card, card);
            ways.put(ClockMethod.Ussd, ussd);
            return ways.entrySet().stream().filter(w -> Boolean.TRUE.equals(w.getValue())).map(Map.Entry::getKey).toList();
        }
    }

    ZoneOffset wallClock() { return ZoneOffset.ofTotalSeconds((int) utcOffset.toSeconds()); }

    /** The day it is there. */
    LocalDate dayOf(OffsetDateTime at) { return at.withOffsetSameInstant(wallClock()).toLocalDate(); }
}
