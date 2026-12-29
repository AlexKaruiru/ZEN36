package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.UUID;

/** An exam sat in a term (CAT 1, mid-term, end of term). Marks are out of outOf; publishing locks them and shows the results. */
@Entity
@Table(name = "exams", schema = "edu")
public class Exam extends AuditableEntity {

    private static final BigDecimal MOST = BigDecimal.valueOf(1000);

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "sat_on", nullable = false)
    private LocalDate satOn;

    @Column(name = "out_of", nullable = false, precision = 7, scale = 2)
    private BigDecimal outOf = BigDecimal.ZERO;

    @Column(name = "scale_code", nullable = false, length = 20)
    private String scaleCode;

    @Column(name = "published_at")
    private OffsetDateTime publishedAt;

    @Column(name = "published_by", length = 100)
    private String publishedBy;

    protected Exam() { }

    public Exam(String code, String name, Term term, LocalDate satOn, BigDecimal outOf, String scaleCode) {
        this.code = checkedCode(code, 30, "Exam code");
        if (unfit(name, 100) || outOf == null || outOf.signum() <= 0 || outOf.compareTo(MOST) > 0 || !fits(outOf, 2) || satOn == null || !term.includes(satOn)) {
            throw EduErrors.invalid("Exam: a name, marks out of 1-1000 and a date inside the term.").toException();
        }
        this.termId = term.getId();
        this.year = term.getYear();
        this.outOf = outOf;
        set(name, satOn, scaleCode);
    }

    private void set(String newName, LocalDate day, String scale) {
        name = newName.strip();
        satOn = day;
        scaleCode = code(scale);
    }

    public void checkOpen() {
        if (isPublished()) {
            throw EduErrors.examNotOpen(code).toException();
        }
    }

    public void change(String newName, Term term, LocalDate day, String scale) {
        checkOpen();
        if (unfit(newName, 100) || day == null || !term.includes(day)) {
            throw EduErrors.invalid("Exam: a name and a date inside the term.").toException();
        }
        set(newName, day, scale);
    }

    public boolean isPublished() { return publishedAt != null; }

    public void publish(String by, OffsetDateTime at) {
        checkOpen();
        publishedAt = at;
        publishedBy = by;
    }

    /** For corrections: the results are hidden until it is published again. */
    public void reopen() {
        publishedAt = null;
        publishedBy = null;
    }

    public boolean takes(BigDecimal score) { return score.signum() >= 0 && score.compareTo(outOf) <= 0 && fits(score, 2); }

    public String getCode() { return code; }

    public String getName() { return name; }

    public UUID getTermId() { return termId; }

    public int getYear() { return year; }

    public LocalDate getSatOn() { return satOn; }

    public BigDecimal getOutOf() { return outOf; }

    public String getScaleCode() { return scaleCode; }

    public OffsetDateTime getPublishedAt() { return publishedAt; }

    public String getPublishedBy() { return publishedBy; }
}
