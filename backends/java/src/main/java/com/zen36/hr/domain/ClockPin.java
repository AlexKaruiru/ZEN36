package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.infrastructure.auditing.NotLogged;
import jakarta.persistence.*;
import java.time.Duration;
import java.time.OffsetDateTime;
import java.util.UUID;

/** What somebody types on a shared tablet. Five wrong ones in a row close it for a quarter of an hour. */
@Entity
@Table(name = "clock_pins", schema = "hr")
public class ClockPin extends AuditableEntity {

    private static final int MAX_FAILURES = 5;
    private static final Duration PAUSE = Duration.ofMinutes(15);

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @NotLogged
    @Column(name = "hash", nullable = false, length = 64)
    private String hash;

    @Column(name = "failures", nullable = false)
    private int failures;

    @Column(name = "closed_until")
    private OffsetDateTime closedUntil;

    protected ClockPin() { }

    public ClockPin(UUID employeeId) { this.employeeId = employeeId; }

    public void set(String pin) {
        if (pin == null || !pin.matches("[0-9]{4,8}") || pin.chars().distinct().count() == 1) {
            throw HrErrors.invalid("A PIN is 4 to 8 digits, not all the same.").toException();
        }
        hash = Secrets.slowHash(pin, employeeId);
        failures = 0;
        closedUntil = null;
    }

    public boolean isClosed(OffsetDateTime now) { return closedUntil != null && closedUntil.isAfter(now); }

    /** Counts the wrong ones: save it either way. */
    public boolean check(String pin, OffsetDateTime now) {
        if (pin != null && !pin.isEmpty() && pin.length() <= 100 && Secrets.same(Secrets.slowHash(pin, employeeId), hash)) {
            failures = 0;
            closedUntil = null;
            return true;
        }
        failures++;
        if (failures >= MAX_FAILURES) {
            failures = 0;
            closedUntil = now.plus(PAUSE);
        }
        return false;
    }

    public UUID getEmployeeId() { return employeeId; }


    public int getFailures() { return failures; }

    public OffsetDateTime getClosedUntil() { return closedUntil; }
}
