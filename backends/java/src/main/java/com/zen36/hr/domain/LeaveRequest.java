package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.sharedkernel.Error;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.LocalTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.temporal.ChronoUnit;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * Leave somebody asked for (approval per policy "hr.leave_request"), whole days or a part of one day. It is entered once: to change it, cancel it and
 * ask again. The number of days is worked out when it is entered and stays.
 */
@Entity
@Table(name = "leave_requests", schema = "hr")
@SQLRestriction("is_deleted = false")
public class LeaveRequest extends ApprovableEntity {

    public static final String RECORD_TYPE = "hr.leave_request";
    static final int MAX_TEXT = 500;
    private static final Error REASON_TOO_LONG = HrErrors.invalid("The reason is at most " + MAX_TEXT + " characters.");

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @Column(name = "employee_code", nullable = false, length = 20)
    private String employeeCode;

    @Column(name = "employee_name", nullable = false, length = 200)
    private String employeeName;

    @Column(name = "type_id", nullable = false)
    private UUID typeId;

    @Column(name = "type_name", nullable = false, length = 100)
    private String typeName;

    @Column(name = "from_date", nullable = false)
    private LocalDate fromDate;

    @Column(name = "to_date", nullable = false)
    private LocalDate toDate;

    /** 1 for whole days; 0.25, 0.5 or 0.75 of one day. */
    @Column(name = "portion", nullable = false, precision = 3, scale = 2)
    private BigDecimal portion = BigDecimal.ZERO;

    /** From what time, for a part of a day. */
    @Column(name = "start_time")
    private LocalTime startTime;

    /** What it takes from the balance. */
    @Column(name = "days", nullable = false, precision = 7, scale = 2)
    private BigDecimal days = BigDecimal.ZERO;

    @Column(name = "reason", length = 500)
    private String reason;

    @Column(name = "cancelled_at")
    private OffsetDateTime cancelledAt;

    @Column(name = "cancelled_by", length = 100)
    private String cancelledBy;

    @Column(name = "cancel_reason", length = 500)
    private String cancelReason;

    protected LeaveRequest() { }

    /** Which days; portion is 1 for whole days, startTime only for a part of one day. */
    public record Span(LocalDate from, LocalDate to, BigDecimal portion, LocalTime startTime) {

        /** What it takes from the balance. */
        public BigDecimal days(LeaveType type, WorkCalendar calendar) {
            if (from.getYear() < 2000 || from.getYear() > 9000 || to.isBefore(from) || from.getYear() != to.getYear()) {
                throw HrErrors.invalid("The last day cannot be before the first, and leave over New Year is entered per year.").toException();
            }
            if (portion.signum() <= 0 || portion.compareTo(BigDecimal.ONE) > 0 || !LeaveType.isQuarters(portion) || (isPart() && !from.equals(to))) {
                throw HrErrors.invalid("Leave is for whole days, or for a quarter, half or three quarters of one day.").toException();
            }
            var days = type.isCountsAllDays() ? ChronoUnit.DAYS.between(from, to) + 1 : calendar.workingDays(from, to);
            if (days == 0) {
                throw HrErrors.LEAVE_NO_WORKING_DAYS.toException();
            }
            return portion.multiply(BigDecimal.valueOf(days));
        }

        public boolean isPart() { return portion.compareTo(BigDecimal.ONE) < 0; }
    }

    public static LeaveRequest create(String number, Employee employee, LeaveType type, Span span, String reason, WorkCalendar calendar) {
        var request = new LeaveRequest();
        request.days = span.days(type, calendar);
        if (!employee.isEmployedOn(span.from()) || !employee.isEmployedOn(span.to())) {
            throw HrErrors.leaveNotEmployed(employee.getName()).toException();
        }
        request.reason = HrErrors.optional(reason, MAX_TEXT, REASON_TOO_LONG);
        request.number = number;
        request.employeeId = employee.getId();
        request.employeeCode = employee.getCode();
        request.employeeName = employee.getName();
        request.typeId = type.getId();
        request.typeName = type.getName();
        request.fromDate = span.from();
        request.toDate = span.to();
        request.portion = span.portion();
        request.startTime = span.isPart() ? span.startTime() : null;
        return request;
    }

    public void cancel(String by, String reason) {
        if (!counts()) {
            throw HrErrors.leaveOver(number).toException();
        }
        cancelReason = HrErrors.optional(reason, MAX_TEXT, REASON_TOO_LONG);
        cancelledAt = OffsetDateTime.now(ZoneOffset.UTC);
        cancelledBy = by;
    }

    /** Asked for or given: it takes days and nothing else fits there. */
    public boolean counts() { return cancelledAt == null && (getStatus() == ApprovalStatus.Pending || getStatus() == ApprovalStatus.Approved); }

    public boolean isGiven() { return cancelledAt == null && isApproved(); }

    public boolean isGivenOn(LocalDate day) { return isGiven() && isOn(day, day); }

    /** On any of these days. */
    public boolean isOn(LocalDate from, LocalDate to) { return !fromDate.isAfter(to) && !toDate.isBefore(from); }

    @Override
    public boolean needsDecision() { return super.needsDecision() && cancelledAt == null; }

    public String getNumber() { return number; }

    public UUID getEmployeeId() { return employeeId; }

    public String getEmployeeCode() { return employeeCode; }

    public String getEmployeeName() { return employeeName; }

    public UUID getTypeId() { return typeId; }

    public String getTypeName() { return typeName; }

    public LocalDate getFromDate() { return fromDate; }

    public LocalDate getToDate() { return toDate; }

    public BigDecimal getPortion() { return portion; }

    public LocalTime getStartTime() { return startTime; }

    public BigDecimal getDays() { return days; }

    public String getReason() { return reason; }

    public OffsetDateTime getCancelledAt() { return cancelledAt; }

    public String getCancelledBy() { return cancelledBy; }

    public String getCancelReason() { return cancelReason; }
}
