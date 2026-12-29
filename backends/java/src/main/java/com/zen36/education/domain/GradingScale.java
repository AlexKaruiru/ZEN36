package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;

/** Grade bands, e.g. 80 and more A (12 points), 75 A- (11). A score is a percentage. */
@Entity
@Table(name = "grading_scales", schema = "edu")
public class GradingScale extends AuditableEntity {

    static final BigDecimal HUNDRED = BigDecimal.valueOf(100);

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private List<GradeBand> bands = new ArrayList<>();

    protected GradingScale() { }

    public record Band(BigDecimal min, String grade, BigDecimal points, String remark) {

        private boolean unfit() {
            return min == null || min.signum() < 0 || min.compareTo(HUNDRED) > 0 || !fits(min, 2) || Checks.unfit(grade, 5) || points == null || points.signum() < 0 || points.compareTo(HUNDRED) > 0
                || longer(clean(remark), 100);
        }
    }

    public GradingScale(String code, String name, List<Band> wanted) {
        this.code = checkedCode(code, 20, "Scale code");
        if (Checks.unfit(name, 100) || wanted.isEmpty() || wanted.size() > 20 || wanted.stream().anyMatch(Band::unfit)
            || wanted.stream().map(b -> b.min().stripTrailingZeros()).distinct().count() != wanted.size() || wanted.stream().noneMatch(b -> b.min().signum() == 0)) {
            throw EduErrors.invalid("Scale: a name and 1-20 bands with distinct minimums 0-100 (one starting at 0), grade up to 5 characters, points 0-100.").toException();
        }
        this.name = name.strip();
        wanted.forEach(b -> bands.add(new GradeBand(this, b)));
    }

    /** The highest first. */
    public List<GradeBand> getBands() { return bands.stream().sorted(Comparator.comparing(GradeBand::getMin).reversed()).toList(); }

    public GradeBand bandOf(BigDecimal score) { return getBands().stream().filter(b -> score.compareTo(b.getMin()) >= 0).findFirst().orElseThrow(); }

    public String getCode() { return code; }

    public String getName() { return name; }
}
