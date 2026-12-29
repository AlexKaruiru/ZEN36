package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.firstOfMonth;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Error;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/**
 * Somebody leaves: the notice, what they have to give back or settle, and whether their pay waits for that. From holdFrom on the monthly payroll leaves
 * them out; after clearance the months held are paid on their own.
 */
@Entity
@Table(name = "departures", schema = "hr")
public class Departure extends AuditableEntity {

    static final int MAX_TEXT = 500;
    static final Error NOTE_TOO_LONG = HrErrors.invalid("A note has at most " + MAX_TEXT + " characters.");
    private static final int MAX_ITEMS = 200;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @Column(name = "employee_code", nullable = false, length = 20)
    private String employeeCode;

    @Column(name = "employee_name", nullable = false, length = 200)
    private String employeeName;

    @Enumerated(EnumType.STRING)
    @Column(name = "reason", nullable = false, length = 20)
    private LeavingReason reason;

    @Column(name = "notice_on", nullable = false)
    private LocalDate noticeOn;

    @Column(name = "last_day", nullable = false)
    private LocalDate lastDay;

    /** First day of the first month whose pay waits; null: paid with everybody until the last day. */
    @Column(name = "hold_from")
    private LocalDate holdFrom;

    @Column(name = "note", length = 500)
    private String note;

    @Column(name = "cleared_at")
    private OffsetDateTime clearedAt;

    @Column(name = "cleared_by", length = 100)
    private String clearedBy;

    @Column(name = "withdrawn_at")
    private OffsetDateTime withdrawnAt;

    @Column(name = "withdrawn_by", length = 100)
    private String withdrawnBy;

    @Column(name = "withdraw_reason", length = 500)
    private String withdrawReason;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<ClearanceItem> items = new ArrayList<>();

    protected Departure() { }

    /** What a notice says of the end: the last day, and from which month on pay waits (null: it does not). */
    public record Terms(LocalDate lastDay, LocalDate holdFrom, String note) { }

    public static Departure create(String number, Employee employee, LeavingReason reason, LocalDate noticeOn, Terms terms, List<ClearanceCheck> checks) {
        var departure = new Departure();
        departure.number = number;
        departure.employeeId = employee.getId();
        departure.employeeCode = employee.getCode();
        departure.employeeName = employee.getName();
        departure.reason = reason;
        departure.noticeOn = noticeOn;
        departure.change(employee, terms);
        checks.forEach(c -> departure.items.add(new ClearanceItem(departure, departure.items.size() + 1, c.getArea(), c.getName())));
        return departure;
    }

    public void change(Employee employee, Terms terms) {
        checkOpen();
        var last = terms.lastDay();
        if (noticeOn.isBefore(employee.getHireDate()) || last.isBefore(noticeOn) || last.isAfter(noticeOn.plusYears(2))) {
            throw HrErrors.invalid("The notice cannot be before the first day of work, nor the last day before the notice or more than two years after it.").toException();
        }
        var hold = terms.holdFrom();
        if (hold != null && (hold.getDayOfMonth() != 1 || hold.isAfter(last) || hold.isBefore(firstOfMonth(noticeOn)))) {
            throw HrErrors.invalid("Pay can wait from the month of the notice up to the month of the last day.").toException();
        }
        note = HrErrors.optional(terms.note(), MAX_TEXT, NOTE_TOO_LONG);
        lastDay = last;
        holdFrom = hold;
        employee.setNotice(last);
    }

    public void addItem(String area, String name) {
        checkOpen();
        var made = ClearanceCheck.create(items.size() + 1, area, name);
        if (items.size() >= MAX_ITEMS) {
            throw HrErrors.invalid("At most " + MAX_ITEMS + " things to clear.").toException();
        }
        items.add(new ClearanceItem(this, items.size() + 1, made.getArea(), made.getName()));
    }

    public void decide(UUID itemId, ClearanceState state, BigDecimal amount, String note, String by) {
        checkOpen();
        items.stream().filter(i -> i.getId().equals(itemId)).findFirst().orElseThrow(() -> HrErrors.notFound("What is to be cleared").toException()).decide(state, amount, note, by);
    }

    /** After the last day, once everything is decided. */
    public void clear(String by, LocalDate today) {
        checkOpen();
        if (lastDay.isAfter(today) || items.stream().anyMatch(i -> i.getState() == ClearanceState.Open)) {
            throw HrErrors.LEAVING_NOT_READY.toException();
        }
        clearedAt = OffsetDateTime.now(ZoneOffset.UTC);
        clearedBy = by;
    }

    /** They stay after all. */
    public void withdraw(Employee employee, String reason, String by) {
        checkOpen();
        withdrawReason = HrErrors.text(reason, MAX_TEXT, HrErrors.invalid("Say why they stay (at most " + MAX_TEXT + " characters)."));
        withdrawnAt = OffsetDateTime.now(ZoneOffset.UTC);
        withdrawnBy = by;
        employee.setNotice(null);
    }

    private void checkOpen() {
        if (clearedAt != null || withdrawnAt != null) {
            throw HrErrors.leavingClosed(number).toException();
        }
    }

    public BigDecimal chargesTotal() { return charged().stream().map(ClearanceItem::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add); }

    /** Not given back. */
    public List<ClearanceItem> charged() { return items.stream().filter(i -> i.getState() == ClearanceState.Charged).toList(); }

    /** The pay of that month waits. */
    public boolean holds(LocalDate period) { return withdrawnAt == null && holdFrom != null && !holdFrom.isAfter(period); }

    public List<ClearanceItem> getItems() { return items; }

    public String getNumber() { return number; }

    public UUID getEmployeeId() { return employeeId; }

    public String getEmployeeCode() { return employeeCode; }

    public String getEmployeeName() { return employeeName; }

    public LeavingReason getReason() { return reason; }

    public LocalDate getNoticeOn() { return noticeOn; }

    public LocalDate getLastDay() { return lastDay; }

    public LocalDate getHoldFrom() { return holdFrom; }

    public String getNote() { return note; }

    public OffsetDateTime getClearedAt() { return clearedAt; }

    public String getClearedBy() { return clearedBy; }

    public OffsetDateTime getWithdrawnAt() { return withdrawnAt; }

    public String getWithdrawnBy() { return withdrawnBy; }

    public String getWithdrawReason() { return withdrawReason; }
}
