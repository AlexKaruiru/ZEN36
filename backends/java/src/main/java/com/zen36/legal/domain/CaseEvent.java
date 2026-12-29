package com.zen36.legal.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;

/** A hearing, filing or other step of a case. */
@Entity
@Table(name = "case_events", schema = "legal")
public class CaseEvent extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "case_id", nullable = false)
    private LegalCase parent;

    @Column(name = "event_date", nullable = false)
    private LocalDate eventDate;

    @Column(name = "description", nullable = false, length = 1000)
    private String description;

    @Column(name = "next_action_on")
    private LocalDate nextActionOn;

    @Column(name = "next_action", length = 500)
    private String nextAction;

    protected CaseEvent() { }

    CaseEvent(LegalCase parent, LocalDate on, String description, LocalDate nextActionOn, String nextAction) {
        this.parent = parent;
        eventDate = on;
        this.description = description;
        this.nextActionOn = nextActionOn;
        this.nextAction = nextAction;
    }

    public LocalDate getEventDate() { return eventDate; }

    public String getDescription() { return description; }

    public LocalDate getNextActionOn() { return nextActionOn; }

    public String getNextAction() { return nextAction; }
}
