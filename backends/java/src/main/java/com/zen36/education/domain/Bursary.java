package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** A bursary, scholarship or discount (sibling, staff child) for a term: a percentage off every fee, or an amount off the term's fees. It counts for invoices not yet
 * raised. */
@Entity
@Table(name = "bursaries", schema = "edu")
public class Bursary extends AuditableEntity {

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "percent", precision = 5, scale = 2)
    private BigDecimal percent;

    @Column(name = "amount", precision = 19, scale = 2)
    private BigDecimal amount;

    protected Bursary() { }

    public Bursary(UUID termId, UUID studentId, String name, BigDecimal percent, BigDecimal amount) {
        if (unfit(name, 100) || percent == null == (amount == null) || percent != null && (EduErrors.unfitMoney(percent) || percent.compareTo(GradingScale.HUNDRED) > 0)
            || amount != null && EduErrors.unfitMoney(amount)) {
            throw EduErrors.invalid("Bursary: a name and either a percent (above 0, up to 100) or an amount above 0, 2 decimals.").toException();
        }
        this.termId = termId;
        this.studentId = studentId;
        this.name = name.strip();
        this.percent = percent;
        this.amount = amount;
    }

    public UUID getTermId() { return termId; }

    public UUID getStudentId() { return studentId; }

    public String getName() { return name; }

    public BigDecimal getPercent() { return percent; }

    public BigDecimal getAmount() { return amount; }
}
