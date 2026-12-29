package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.UUID;

/** Several exams weighted into one result, for a term (CAT 30% and end of term 70%) or a whole year (no term). The weights add up to 100; a student who missed a part is
 * averaged over the parts sat. */
@Entity
@Table(name = "combinations", schema = "edu")
public class Combination extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "term_id")
    private UUID termId;

    @Column(name = "scale_code", nullable = false, length = 20)
    private String scaleCode;

    @OneToMany(mappedBy = "parent", cascade = {CascadeType.PERSIST, CascadeType.REMOVE})
    @OrderBy("id")
    private List<CombinationPart> parts = new ArrayList<>();

    protected Combination() { }

    public record Part(Exam exam, BigDecimal weight) { }

    /** term: null for a whole year. */
    public Combination(String code, String name, int year, Term term, String scaleCode, List<Part> wanted) {
        this.code = checkedCode(code, 30, "Combination code");
        if (unfit(name, 100) || wanted.isEmpty() || wanted.size() > 20 || wanted.stream().anyMatch(p -> p.weight() == null || p.weight().signum() <= 0 || !fits(p.weight(), 2))
            || wanted.stream().map(Part::weight).reduce(BigDecimal.ZERO, BigDecimal::add).compareTo(GradingScale.HUNDRED) != 0
            || wanted.stream().map(p -> p.exam().getId()).distinct().count() != wanted.size()) {
            throw EduErrors.invalid("Combination: a name and 1-20 different exams whose weights add up to 100.").toException();
        }
        if (wanted.stream().anyMatch(p -> p.exam().getYear() != year || term != null && !p.exam().getTermId().equals(term.getId()))) {
            throw EduErrors.invalid("Every exam must be in the combination's year (and term, for a term combination).").toException();
        }
        this.name = name.strip();
        this.year = year;
        this.termId = term == null ? null : term.getId();
        this.scaleCode = code(scaleCode);
        wanted.forEach(p -> parts.add(new CombinationPart(this, p.exam().getId(), p.weight())));
    }

    public List<CombinationPart> getParts() { return Collections.unmodifiableList(parts); }

    public String getCode() { return code; }

    public String getName() { return name; }

    public int getYear() { return year; }

    public UUID getTermId() { return termId; }

    public String getScaleCode() { return scaleCode; }
}
