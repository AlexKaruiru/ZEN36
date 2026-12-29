package com.zen36.desk.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.util.UUID;

/** A word on a ticket. */
@Entity(name = "StaffTicketComment")
@Table(name = "ticket_comments", schema = "desk")
public class TicketComment {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id;

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ticket_id", nullable = false)
    private Ticket parent;

    @Column(name = "body", nullable = false, length = Ticket.MAX_TEXT)
    private String body;

    @Column(name = "written_by", nullable = false, length = 100)
    private String writtenBy;

    @Column(name = "written_at", nullable = false)
    private OffsetDateTime writtenAt;

    protected TicketComment() { }

    TicketComment(Ticket parent, String body, String writtenBy, OffsetDateTime writtenAt) {
        id = Ids.newId();
        this.parent = parent;
        this.body = body;
        this.writtenBy = writtenBy;
        this.writtenAt = writtenAt;
    }

    public UUID getId() { return id; }

    public Ticket getParent() { return parent; }

    public String getBody() { return body; }

    public String getWrittenBy() { return writtenBy; }

    public OffsetDateTime getWrittenAt() { return writtenAt; }
}
