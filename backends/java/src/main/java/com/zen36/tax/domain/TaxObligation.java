package com.zen36.tax.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.time.LocalDate;

/** A monthly tax the business files and pays, due on a day of the following month. */
@Entity
@Table(name = "obligations", schema = "tax")
public class TaxObligation extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Convert(converter = ObligationKind.Column.class)
    @Column(name = "kind", nullable = false)
    private ObligationKind kind;

    /** Day of the month after the period (1-28). */
    @Column(name = "due_day", nullable = false)
    private int dueDay;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    /** The first month to file, as its first day (e.g. when the business registered). Null: every month. */
    @Column(name = "starts_on")
    private LocalDate startsOn;

    protected TaxObligation() { }

    public static TaxObligation create(String code, String name, ObligationKind kind, int dueDay, LocalDate startsOn) {
        if (TaxErrors.badCode(code, 20) || unfit(name, 100) || kind == null || dueDay < 1 || dueDay > 28) {
            throw TaxErrors.invalid("Obligation: code, name, kind and a due day 1-28 of the following month.").toException();
        }
        var obligation = new TaxObligation();
        obligation.code = Checks.code(code);
        obligation.kind = kind;
        obligation.update(name, dueDay, true, startsOn);
        return obligation;
    }

    public void update(String name, int dueDay, boolean active, LocalDate startsOn) {
        if (unfit(name, 100) || dueDay < 1 || dueDay > 28) {
            throw TaxErrors.invalid("Obligation: a name and a due day 1-28.").toException();
        }
        this.name = name.trim();
        this.dueDay = dueDay;
        isActive = active;
        this.startsOn = startsOn == null ? null : Checks.firstOfMonth(startsOn);
    }

    public boolean covers(int year, int month) { return startsOn == null || !LocalDate.of(year, month, 1).isBefore(startsOn); }

    public LocalDate dueDate(int year, int month) { return LocalDate.of(year, month, 1).plusMonths(1).plusDays(dueDay - 1L); }

    public String getCode() { return code; }

    public String getName() { return name; }

    public ObligationKind getKind() { return kind; }

    public int getDueDay() { return dueDay; }

    public boolean isActive() { return isActive; }

    public LocalDate getStartsOn() { return startsOn; }
}
