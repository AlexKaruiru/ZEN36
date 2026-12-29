package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** Days given or taken by hand (opening balance, a correction), or carried over from the year before. */
@Entity
@Table(name = "leave_adjustments", schema = "hr")
public class LeaveAdjustment extends AuditableEntity {

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @Column(name = "type_id", nullable = false)
    private UUID typeId;

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "days", nullable = false, precision = 7, scale = 2)
    private BigDecimal days = BigDecimal.ZERO;

    /** One per employee, type and year; worked out again when the carry-over is repeated. */
    @Column(name = "is_carry_over", nullable = false)
    private boolean isCarryOver;

    @Column(name = "reason", nullable = false, length = 500)
    private String reason;

    protected LeaveAdjustment() { }

    public static LeaveAdjustment create(Employee employee, LeaveType type, int year, BigDecimal days, String reason) {
        if (type.getDaysPerYear() == null) {
            throw HrErrors.invalid(type.getName() + " has no limit, so there is no balance to change.").toException();
        }
        if (year < 2000 || year > 9000 || days.signum() == 0 || days.abs().compareTo(BigDecimal.valueOf(366)) > 0 || !LeaveType.isQuarters(days) || unfit(reason, LeaveRequest.MAX_TEXT)) {
            throw HrErrors.invalid("Give the days in quarters of a day, more or fewer but not 0, and say why.").toException();
        }
        return new LeaveAdjustment(employee.getId(), type.getId(), year, days, reason.trim());
    }

    public static LeaveAdjustment carryOver(UUID employeeId, UUID typeId, int year, BigDecimal days) {
        var adjustment = new LeaveAdjustment(employeeId, typeId, year, days, "Carried over from " + (year - 1));
        adjustment.isCarryOver = true;
        return adjustment;
    }

    private LeaveAdjustment(UUID employeeId, UUID typeId, int year, BigDecimal days, String reason) {
        this.employeeId = employeeId;
        this.typeId = typeId;
        this.year = year;
        this.days = days;
        this.reason = reason;
    }

    /** The carry-over again, after more leave was taken or given back. */
    public void setCarryOver(BigDecimal days) { this.days = days; }

    public UUID getEmployeeId() { return employeeId; }

    public UUID getTypeId() { return typeId; }

    public int getYear() { return year; }

    public BigDecimal getDays() { return days; }

    public boolean isCarryOver() { return isCarryOver; }

    public String getReason() { return reason; }
}
