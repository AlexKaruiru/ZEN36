package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** An exam and what it counts for, in percent. */
@Entity
@Table(name = "combination_parts", schema = "edu")
public class CombinationPart {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "combination_id", nullable = false)
    private Combination parent;

    @Column(name = "exam_id", nullable = false)
    private UUID examId;

    @Column(name = "weight", nullable = false, precision = 5, scale = 2)
    private BigDecimal weight = BigDecimal.ZERO;

    protected CombinationPart() { }

    CombinationPart(Combination parent, UUID examId, BigDecimal weight) {
        this.parent = parent;
        this.examId = examId;
        this.weight = weight;
    }

    public UUID getId() { return id; }

    public UUID getExamId() { return examId; }

    public BigDecimal getWeight() { return weight; }
}
