package com.zen36.desk.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A step tickets go through, under the client's own name. */
@Entity
@Table(name = "stages", schema = "desk")
public class TicketStage extends AuditableEntity {

    public static final int MAX_NAME = 60;

    @Column(name = "name", nullable = false, length = 60)
    private String name;

    /** Never changes: tickets stand here because of it. */
    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private StageKind kind;

    @Column(name = "position", nullable = false)
    private int position;

    /** Out of use, tickets that stand here can only leave. */
    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected TicketStage() { }

    public TicketStage(String name, StageKind kind, int position, boolean isActive) {
        this.kind = kind;
        change(name, position, isActive);
    }

    public final void change(String newName, int newPosition, boolean inUse) {
        name = newName;
        position = newPosition;
        isActive = inUse;
    }

    public TicketStatus status() { return kind.status(); }

    public String getName() { return name; }

    public StageKind getKind() { return kind; }

    public int getPosition() { return position; }

    public boolean isActive() { return isActive; }
}
