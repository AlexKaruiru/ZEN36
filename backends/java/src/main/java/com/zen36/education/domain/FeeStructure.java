package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.UUID;

/** What a grade pays in a term. Fixed once billed. */
@Entity
@Table(name = "fee_structures", schema = "edu")
public class FeeStructure extends AuditableEntity {

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "grade_id", nullable = false)
    private UUID gradeId;

    @Column(name = "billed", nullable = false)
    private boolean billed;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("id")
    private List<FeeLine> lines = new ArrayList<>();

    protected FeeStructure() { }

    public record NewLine(String description, String incomeAccountCode, BigDecimal amount, boolean boardersOnly, boolean optional) {

        private boolean unfit() { return Checks.unfit(description, 200) || Checks.unfit(incomeAccountCode, 20) || EduErrors.unfitMoney(amount); }
    }

    public FeeStructure(UUID termId, UUID gradeId, List<NewLine> lines) {
        this.termId = termId;
        this.gradeId = gradeId;
        replace(lines);
    }

    public final void replace(List<NewLine> newLines) {
        if (newLines.isEmpty() || newLines.size() > 50 || newLines.stream().anyMatch(NewLine::unfit)
            || newLines.stream().map(l -> code(l.description())).distinct().count() != newLines.size()) {
            throw EduErrors.invalid("Fee structure: 1-50 lines, each with a description, an income account and an amount above 0 (2 decimals); descriptions unique.").toException();
        }
        lines.clear();
        newLines.forEach(l -> lines.add(new FeeLine(this, l)));
    }

    public void markBilled() { billed = true; }

    public BigDecimal total() { return lines.stream().map(FeeLine::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add); }

    public List<FeeLine> getLines() { return Collections.unmodifiableList(lines); }

    public UUID getTermId() { return termId; }

    public UUID getGradeId() { return gradeId; }

    public boolean isBilled() { return billed; }
}
