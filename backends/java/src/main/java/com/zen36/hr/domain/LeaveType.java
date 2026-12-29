package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.fits;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;

/** Annual, sick, maternity: what the client's rules and the law of the country give. */
@Entity
@Table(name = "leave_types", schema = "hr")
public class LeaveType extends AuditableEntity {

    private static final BigDecimal YEAR = BigDecimal.valueOf(366);

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    /** For a full year; null: no limit is kept (e.g. unpaid leave). */
    @Column(name = "days_per_year", precision = 7, scale = 2)
    private BigDecimal daysPerYear;

    /** Unpaid leave is only marked as such: payroll does not take it off by itself yet. */
    @Column(name = "is_paid", nullable = false)
    private boolean isPaid;

    /** Rest days and holidays inside the leave count too (maternity leave in many countries). */
    @Column(name = "counts_all_days", nullable = false)
    private boolean countsAllDays;

    /** At most so many unused days go on to the next year; 0: they are lost. */
    @Column(name = "carry_over_days", nullable = false, precision = 7, scale = 2)
    private BigDecimal carryOverDays = BigDecimal.ZERO;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected LeaveType() { }

    public static LeaveType create(String code, String name, BigDecimal daysPerYear, boolean isPaid, boolean countsAllDays, BigDecimal carryOverDays) {
        var type = new LeaveType();
        type.code = HrErrors.checkedCode(code);
        type.countsAllDays = countsAllDays;
        type.update(name, daysPerYear, isPaid, carryOverDays, true);
        return type;
    }

    /** How days are counted stays: leave already entered was counted that way. */
    public void update(String name, BigDecimal daysPerYear, boolean isPaid, BigDecimal carryOverDays, boolean isActive) {
        this.name = HrErrors.text(name, 100, HrErrors.invalid("Give the leave type a name of up to 100 characters."));
        var perYearFits = daysPerYear == null ? carryOverDays.signum() <= 0 : daysPerYear.signum() > 0 && daysPerYear.compareTo(YEAR) <= 0 && isQuarters(daysPerYear);
        if (!perYearFits || carryOverDays.signum() < 0 || carryOverDays.compareTo(YEAR) > 0 || !isQuarters(carryOverDays)) {
            throw HrErrors.invalid("Days are 0.25 to 366 a year in quarters of a day; only a type with a limit can carry days over.").toException();
        }
        this.daysPerYear = daysPerYear;
        this.isPaid = isPaid;
        this.carryOverDays = carryOverDays;
        this.isActive = isActive;
    }

    static boolean isQuarters(BigDecimal days) { return fits(days.multiply(BigDecimal.valueOf(4)), 0); }

    /** For a year in which somebody started later: by whole months, to the nearest quarter of a day. Null: no limit. */
    public BigDecimal entitled(LocalDate hired, int year) {
        if (daysPerYear == null || hired.getYear() < year) {
            return daysPerYear;
        }
        // days x months / 12, in quarters
        return hired.getYear() > year ? BigDecimal.ZERO
            : daysPerYear.multiply(BigDecimal.valueOf(13 - hired.getMonthValue())).divide(BigDecimal.valueOf(3), 0, RoundingMode.HALF_UP).divide(BigDecimal.valueOf(4));
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public BigDecimal getDaysPerYear() { return daysPerYear; }

    public boolean isPaid() { return isPaid; }

    public boolean isCountsAllDays() { return countsAllDays; }

    public BigDecimal getCarryOverDays() { return carryOverDays; }

    public boolean isActive() { return isActive; }
}
