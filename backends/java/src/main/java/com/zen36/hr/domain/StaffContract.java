package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.Objects;
import java.util.UUID;
import java.util.stream.Stream;

/**
 * On what terms somebody works here. A renewal or a change of terms is the next contract: it takes over from its first day, so the older ones are the
 * history. It does not touch pay: who works on after the end is still paid, and HR is reminded.
 */
@Entity
@Table(name = "staff_contracts", schema = "hr")
public class StaffContract extends AuditableEntity {

    private static final int MAX_TEXT = 500;
    private static final int MOST_YEARS = 10;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @Column(name = "employee_code", nullable = false, length = 20)
    private String employeeCode;

    @Column(name = "employee_name", nullable = false, length = 200)
    private String employeeName;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private StaffContractKind kind;

    @Column(name = "starts_on", nullable = false)
    private LocalDate startsOn;

    /** As agreed. */
    @Column(name = "ends_on")
    private LocalDate endsOn;

    @Column(name = "probation_ends_on")
    private LocalDate probationEndsOn;

    /** The probation is passed. */
    @Column(name = "confirmed_on")
    private LocalDate confirmedOn;

    @Column(name = "confirmed_by", length = 100)
    private String confirmedBy;

    @Column(name = "note", length = 500)
    private String note;

    @Column(name = "cancelled_at")
    private OffsetDateTime cancelledAt;

    @Column(name = "cancelled_by", length = 100)
    private String cancelledBy;

    @Column(name = "cancel_reason", length = 500)
    private String cancelReason;

    protected StaffContract() { }

    public record Terms(StaffContractKind kind, LocalDate startsOn, LocalDate endsOn, LocalDate probationEndsOn, String note) { }

    /** before: the one before that counts, or null. */
    public static StaffContract create(String number, Employee employee, StaffContract before, Terms terms, int mostProbationMonths) {
        var contract = new StaffContract();
        contract.number = number;
        contract.employeeId = employee.getId();
        contract.employeeCode = employee.getCode();
        contract.employeeName = employee.getName();
        contract.change(employee, before, terms, mostProbationMonths);
        return contract;
    }

    public void change(Employee employee, StaffContract before, Terms t, int mostProbationMonths) {
        checkCounts();
        var from = t.startsOn();
        if (!employee.isEmployedOn(from)) {
            throw HrErrors.invalid(employee.getName() + " does not work here on the first day of this contract.").toException();
        }
        if (before != null && !from.isAfter(before.startsOn)) {
            throw HrErrors.invalid("The next contract starts after " + before.number + ", which started on " + before.startsOn + ".").toException();
        }
        var end = t.endsOn();
        if ((t.kind() == StaffContractKind.Permanent) != (end == null) || (end != null && (end.isBefore(from) || end.isAfter(from.plusYears(MOST_YEARS))))) {
            throw HrErrors.invalid("A permanent contract has no last day; every other kind has one, at most ten years after the first.").toException();
        }
        var probation = t.probationEndsOn();
        if (probation != null && (probation.isBefore(from) || !probation.isBefore(from.plusMonths(mostProbationMonths)) || (end != null && probation.isAfter(end)))) {
            throw HrErrors.invalid("Probation ends within the contract, and at most " + mostProbationMonths + " months after its first day.").toException();
        }
        var words = HrErrors.optional(t.note(), MAX_TEXT, HrErrors.invalid("A note has at most " + MAX_TEXT + " characters."));
        if (confirmedOn != null && (!Objects.equals(probation, probationEndsOn) || from.isAfter(confirmedOn))) {
            throw HrErrors.contractConfirmed(number).toException();
        }
        kind = t.kind();
        startsOn = from;
        endsOn = end;
        probationEndsOn = probation;
        note = words;
    }

    public void confirm(LocalDate on, String by, LocalDate today) {
        checkCounts();
        if (!waitsForConfirmation()) {
            throw HrErrors.contractConfirmed(number).toException();
        }
        if (on.isBefore(startsOn) || on.isAfter(today)) {
            throw HrErrors.invalid("Probation is passed on a day of this contract, today at the latest.").toException();
        }
        confirmedOn = on;
        confirmedBy = by;
    }

    public void cancel(String reason, String by) {
        checkCounts();
        cancelReason = HrErrors.text(reason, MAX_TEXT, HrErrors.invalid("Say why (at most " + MAX_TEXT + " characters)."));
        cancelledAt = OffsetDateTime.now(ZoneOffset.UTC);
        cancelledBy = by;
    }

    private void checkCounts() {
        if (!counts()) {
            throw HrErrors.contractClosed(number).toException();
        }
    }

    public boolean counts() { return cancelledAt == null; }

    /** On probation, and nobody said how it went. */
    public boolean waitsForConfirmation() { return counts() && probationEndsOn != null && confirmedOn == null; }

    /** The day it really ends: a later contract (next, or null) or the last day of work may come first. Null: open. */
    public LocalDate lastDay(StaffContract next, LocalDate exitDate) {
        return Stream.of(endsOn, next == null ? null : next.startsOn.minusDays(1), exitDate).filter(Objects::nonNull).min(Comparator.naturalOrder()).orElse(null);
    }

    public StaffContractState state(StaffContract next, LocalDate exitDate, LocalDate today) {
        if (!counts()) {
            return StaffContractState.Cancelled;
        }
        if (next != null && !next.startsOn.isAfter(today)) {
            return StaffContractState.Replaced;
        }
        var last = lastDay(next, exitDate);
        if (last != null && last.isBefore(today)) {
            return StaffContractState.Ended;
        }
        return startsOn.isAfter(today) ? StaffContractState.Coming : StaffContractState.Running;
    }

    public String getNumber() { return number; }

    public UUID getEmployeeId() { return employeeId; }

    public String getEmployeeCode() { return employeeCode; }

    public String getEmployeeName() { return employeeName; }

    public StaffContractKind getKind() { return kind; }

    public LocalDate getStartsOn() { return startsOn; }

    public LocalDate getEndsOn() { return endsOn; }

    public LocalDate getProbationEndsOn() { return probationEndsOn; }

    public LocalDate getConfirmedOn() { return confirmedOn; }

    public String getConfirmedBy() { return confirmedBy; }

    public String getNote() { return note; }

    public OffsetDateTime getCancelledAt() { return cancelledAt; }

    public String getCancelledBy() { return cancelledBy; }

    public String getCancelReason() { return cancelReason; }
}
