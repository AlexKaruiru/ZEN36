package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** From this score on, this grade. */
@Entity
@Table(name = "grade_bands", schema = "edu")
public class GradeBand {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "scale_id", nullable = false)
    private GradingScale parent;

    @Column(name = "min", nullable = false, precision = 5, scale = 2)
    private BigDecimal min = BigDecimal.ZERO;

    @Column(name = "grade", nullable = false, length = 5)
    private String grade;

    @Column(name = "points", nullable = false, precision = 5, scale = 2)
    private BigDecimal points = BigDecimal.ZERO;

    @Column(name = "remark", length = 100)
    private String remark;

    protected GradeBand() { }

    GradeBand(GradingScale parent, GradingScale.Band band) {
        this.parent = parent;
        this.min = band.min();
        this.grade = band.grade().strip();
        this.points = band.points();
        this.remark = clean(band.remark());
    }

    public UUID getId() { return id; }

    public BigDecimal getMin() { return min; }

    public String getGrade() { return grade; }

    public BigDecimal getPoints() { return points; }

    public String getRemark() { return remark; }
}
