package com.zen36.education.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.UUID;

/** A student takes an optional fee (by its description in capitals) in a term. */
@Entity
@Table(name = "fee_opt_ins", schema = "edu")
public class FeeOptIn extends AuditableEntity {

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    /** The fee line's description in upper case. */
    @Column(name = "item", nullable = false, length = 200)
    private String item;

    protected FeeOptIn() { }

    public FeeOptIn(UUID termId, UUID studentId, String item) {
        this.termId = termId;
        this.studentId = studentId;
        this.item = item;
    }

    public UUID getTermId() { return termId; }

    public UUID getStudentId() { return studentId; }

    public String getItem() { return item; }
}
