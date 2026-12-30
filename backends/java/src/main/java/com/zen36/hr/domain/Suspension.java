package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.List;
import java.util.UUID;

/**
 * Somebody may not work for a time, with all, a part or none of their pay. It lasts until it is ended, not until the day it was expected to: payroll and the
 * clock go by that.
 */
@Entity
@Table(name = "suspensions", schema = "hr")
public class Suspension extends AuditableEntity {

    private static final int MAX_TEXT = 500;
    private static final int WHOLE = 100;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @Column(name = "employee_code", nullable = false, length = 20)
    private String employeeCode;

    @Column(name = "employee_name", nullable = false, length = 200)
    private String employeeName;

    @Column(name = "from_date", nullable = false)
    private LocalDate fromDate;

    @Column(name = "expected_until")
    private LocalDate expectedUntil;

    /** What part of their pay they keep, 0 to 100. */
    @Column(name = "pay_percent", nullable = false)
    private int payPercent;

    /** They cannot sign in while it lasts. */
    @Column(name = "close_sign_in", nullable = false)
    private boolean closeSignIn;

    @Column(name = "reason", nullable = false, length = 500)
    private String reason;

    /** The last day of it. */
    @Column(name = "ended_on")
    private LocalDate endedOn;

    @Enumerated(EnumType.STRING)
    @Column(name = "outcome", length = 20)
    private SuspensionOutcome outcome;

    @Column(name = "end_note", length = 500)
    private String endNote;

    @Column(name = "ended_at")
    private OffsetDateTime endedAt;

    @Column(name = "ended_by", length = 100)
    private String endedBy;

    @Column(name = "cancelled_at")
    private OffsetDateTime cancelledAt;

    @Column(name = "cancelled_by", length = 100)
    private String cancelledBy;

    @Column(name = "cancel_reason", length = 500)
    private String cancelReason;

    protected Suspension() { }

    public record Terms(LocalDate expectedUntil, int payPercent, boolean closeSignIn, String reason) { }

    /** others: all earlier ones of this person. */
    public static Suspension create(String number, Employee employee, List<Suspension> others, LocalDate fromDate, Terms terms) {
        if (!employee.isEmployedOn(fromDate)) {
            throw HrErrors.leaveNotEmployed(employee.getName()).toException();
        }
        others.stream().filter(o -> o.cancelledAt == null && (o.endedOn == null || !o.endedOn.isBefore(fromDate))).findFirst().ifPresent(o -> {
            throw HrErrors.suspensionClash(o.number).toException();
        });
        var made = new Suspension();
        made.number = number;
        made.employeeId = employee.getId();
        made.employeeCode = employee.getCode();
        made.employeeName = employee.getName();
        made.fromDate = fromDate;
        made.change(terms);
        return made;
    }

    public void change(Terms t) {
        checkOpen();
        var bad = HrErrors.invalid("Say why (at most " + MAX_TEXT + " characters). The part that is paid is 0 to 100 percent, and it cannot be expected to end before it starts.");
        var why = HrErrors.text(t.reason(), MAX_TEXT, bad);
        if (t.payPercent() < 0 || t.payPercent() > WHOLE || (t.expectedUntil() != null && t.expectedUntil().isBefore(fromDate))) {
            throw bad.toException();
        }
        expectedUntil = t.expectedUntil();
        payPercent = t.payPercent();
        closeSignIn = t.closeSignIn();
        reason = why;
    }

    public void end(LocalDate on, SuspensionOutcome result, String words, String by, LocalDate today) {
        checkOpen();
        var bad = HrErrors.invalid("The last day is not before the first and at most a month ahead; a note has at most " + MAX_TEXT + " characters.");
        if (on.isBefore(fromDate) || on.isAfter(today.plusMonths(1))) {
            throw bad.toException();
        }
        endNote = HrErrors.optional(words, MAX_TEXT, bad);
        endedOn = on;
        outcome = result;
        endedAt = OffsetDateTime.now(ZoneOffset.UTC);
        endedBy = by;
    }

    public void cancel(String why, String by) {
        checkOpen();
        cancelReason = HrErrors.text(why, MAX_TEXT, HrErrors.invalid("Say why (at most " + MAX_TEXT + " characters)."));
        cancelledAt = OffsetDateTime.now(ZoneOffset.UTC);
        cancelledBy = by;
    }

    private void checkOpen() {
        if (endedOn != null || cancelledAt != null) {
            throw HrErrors.suspensionClosed(number).toException();
        }
    }

    public boolean covers(LocalDate day) { return cancelledAt == null && !fromDate.isAfter(day) && (endedOn == null || !endedOn.isBefore(day)); }

    /** What part of one of its days is not paid. */
    public BigDecimal unpaidPart() { return BigDecimal.valueOf(WHOLE - (long) payPercent, 2); }

    public SuspensionState state(LocalDate today) {
        if (cancelledAt != null) {
            return SuspensionState.Cancelled;
        }
        if (endedOn != null && endedOn.isBefore(today)) {
            return SuspensionState.Ended;
        }
        return fromDate.isAfter(today) ? SuspensionState.Coming : SuspensionState.Running;
    }

    public String getNumber() { return number; }

    public UUID getEmployeeId() { return employeeId; }

    public String getEmployeeCode() { return employeeCode; }

    public String getEmployeeName() { return employeeName; }

    public LocalDate getFromDate() { return fromDate; }

    public LocalDate getExpectedUntil() { return expectedUntil; }

    public int getPayPercent() { return payPercent; }

    public boolean isCloseSignIn() { return closeSignIn; }

    public String getReason() { return reason; }

    public LocalDate getEndedOn() { return endedOn; }

    public SuspensionOutcome getOutcome() { return outcome; }

    public String getEndNote() { return endNote; }

    public OffsetDateTime getEndedAt() { return endedAt; }

    public String getEndedBy() { return endedBy; }

    public OffsetDateTime getCancelledAt() { return cancelledAt; }

    public String getCancelledBy() { return cancelledBy; }

    public String getCancelReason() { return cancelReason; }
}
