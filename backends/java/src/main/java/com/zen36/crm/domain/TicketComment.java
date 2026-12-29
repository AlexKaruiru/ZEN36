package com.zen36.crm.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/** A word on a ticket; internal ones are for staff only, not shown to the customer. */
@Entity
@Table(name = "ticket_comments", schema = "crm")
public class TicketComment extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ticket_id", nullable = false)
    private Ticket parent;

    @Column(name = "body", nullable = false, length = 2000)
    private String body;

    /** Staff-only note, not shown to the customer. */
    @Column(name = "is_internal", nullable = false)
    private boolean isInternal;

    @Column(name = "written_at", nullable = false)
    private OffsetDateTime writtenAt;

    protected TicketComment() { }

    TicketComment(Ticket parent, String body, boolean isInternal) {
        this.parent = parent;
        this.body = body;
        this.isInternal = isInternal;
        writtenAt = OffsetDateTime.now(ZoneOffset.UTC);
    }

    public String getBody() { return body; }

    public boolean isInternal() { return isInternal; }

    public OffsetDateTime getWrittenAt() { return writtenAt; }
}
