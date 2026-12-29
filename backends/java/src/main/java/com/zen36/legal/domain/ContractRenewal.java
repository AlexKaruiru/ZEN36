package com.zen36.legal.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;

/** One extension of a contract. */
@Entity
@Table(name = "contract_renewals", schema = "legal")
public class ContractRenewal extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "contract_id", nullable = false)
    private LegalContract parent;

    @Column(name = "previous_end_date", nullable = false)
    private LocalDate previousEndDate;

    @Column(name = "new_end_date", nullable = false)
    private LocalDate newEndDate;

    @Column(name = "note", length = 1000)
    private String note;

    protected ContractRenewal() { }

    ContractRenewal(LegalContract parent, LocalDate previousEnd, LocalDate newEnd, String note) {
        this.parent = parent;
        previousEndDate = previousEnd;
        newEndDate = newEnd;
        this.note = note;
    }

    public LocalDate getPreviousEndDate() { return previousEndDate; }

    public LocalDate getNewEndDate() { return newEndDate; }

    public String getNote() { return note; }
}
