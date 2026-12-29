package com.zen36.legal.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;

/** One due date that was met. evidenceReference: e.g. a document number or the regulator's receipt number. */
@Entity
@Table(name = "obligation_completions", schema = "legal")
public class ObligationCompletion extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "obligation_id", nullable = false)
    private Obligation parent;

    @Column(name = "due_date", nullable = false)
    private LocalDate dueDate;

    @Column(name = "completed_on", nullable = false)
    private LocalDate completedOn;

    @Column(name = "note", length = 1000)
    private String note;

    /** e.g. an EDMS document number or the regulator's receipt number. */
    @Column(name = "evidence_reference", length = 100)
    private String evidenceReference;

    protected ObligationCompletion() { }

    ObligationCompletion(Obligation parent, LocalDate dueDate, LocalDate completedOn, String note, String evidenceReference) {
        this.parent = parent;
        this.dueDate = dueDate;
        this.completedOn = completedOn;
        this.note = note;
        this.evidenceReference = evidenceReference;
    }

    public boolean isLate() { return completedOn.isAfter(dueDate); }

    public LocalDate getDueDate() { return dueDate; }

    public LocalDate getCompletedOn() { return completedOn; }

    public String getNote() { return note; }

    public String getEvidenceReference() { return evidenceReference; }
}
