package com.zen36.desk.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.util.UUID;

/** One step in the life of a ticket. Never changed or deleted. */
@Entity(name = "StaffTicketEvent")
@Table(name = "ticket_events", schema = "desk")
public class TicketEvent {

    public static final int MAX_NOTE = 500;

    @Id
    @Column(name = "id", nullable = false)
    private UUID id;

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ticket_id", nullable = false)
    private Ticket parent;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private TicketEventKind kind;

    @Column(name = "done_by", nullable = false, length = 100)
    private String doneBy;

    @Column(name = "done_at", nullable = false)
    private OffsetDateTime doneAt;

    /** The person, the severity or the stage before. */
    @Column(name = "from_value", length = 100)
    private String fromValue;

    @Column(name = "to_value", length = 100)
    private String toValue;

    @Column(name = "note", length = MAX_NOTE)
    private String note;

    protected TicketEvent() { }

    TicketEvent(Ticket parent, TicketEventKind kind, String doneBy, OffsetDateTime doneAt, String fromValue, String toValue, String note) {
        id = Ids.newId();
        this.parent = parent;
        this.kind = kind;
        this.doneBy = doneBy;
        this.doneAt = doneAt;
        this.fromValue = fromValue;
        this.toValue = toValue;
        this.note = note;
    }

    public UUID getId() { return id; }

    public Ticket getParent() { return parent; }

    public TicketEventKind getKind() { return kind; }

    public String getDoneBy() { return doneBy; }

    public OffsetDateTime getDoneAt() { return doneAt; }

    public String getFromValue() { return fromValue; }

    public String getToValue() { return toValue; }

    public String getNote() { return note; }
}
