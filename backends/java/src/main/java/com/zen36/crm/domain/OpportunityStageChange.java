package com.zen36.crm.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;

/** One step of an opportunity. Never changed. */
@Entity
@Table(name = "opportunity_stage_changes", schema = "crm")
public class OpportunityStageChange extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "opportunity_id", nullable = false)
    private Opportunity parent;

    @Enumerated(EnumType.STRING)
    @Column(name = "from_stage", nullable = false, length = 20)
    private OpportunityStage fromStage;

    @Enumerated(EnumType.STRING)
    @Column(name = "to_stage", nullable = false, length = 20)
    private OpportunityStage toStage;

    @Column(name = "changed_on", nullable = false)
    private LocalDate changedOn;

    @Column(name = "note", length = 500)
    private String note;

    protected OpportunityStageChange() { }

    OpportunityStageChange(Opportunity parent, OpportunityStage from, OpportunityStage to, LocalDate on, String note) {
        this.parent = parent;
        fromStage = from;
        toStage = to;
        changedOn = on;
        this.note = note;
    }

    public OpportunityStage getFromStage() { return fromStage; }

    public OpportunityStage getToStage() { return toStage; }

    public LocalDate getChangedOn() { return changedOn; }

    public String getNote() { return note; }
}
