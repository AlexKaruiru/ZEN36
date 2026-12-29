package com.zen36.desk.domain;

import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.util.UUID;

/** A file on a ticket or on a comment. The bytes lie in the store under its id. */
@Entity(name = "StaffTicketFile")
@Table(name = "ticket_files", schema = "desk")
public class TicketFile {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id;

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ticket_id", nullable = false)
    private Ticket parent;

    @Column(name = "comment_id")
    private UUID commentId;

    @Column(name = "file_name", nullable = false, length = 200)
    private String fileName;

    @Column(name = "content_type", nullable = false, length = 100)
    private String contentType;

    @Column(name = "size_bytes", nullable = false)
    private long sizeBytes;

    @Column(name = "added_by", nullable = false, length = 100)
    private String addedBy;

    @Column(name = "added_at", nullable = false)
    private OffsetDateTime addedAt;

    protected TicketFile() { }

    TicketFile(UUID id, Ticket parent, UUID commentId, String fileName, String contentType, long sizeBytes, String addedBy, OffsetDateTime addedAt) {
        this.id = id;
        this.parent = parent;
        this.commentId = commentId;
        this.fileName = fileName;
        this.contentType = contentType;
        this.sizeBytes = sizeBytes;
        this.addedBy = addedBy;
        this.addedAt = addedAt;
    }

    public UUID getId() { return id; }

    public Ticket getParent() { return parent; }

    public UUID getCommentId() { return commentId; }

    public String getFileName() { return fileName; }

    public String getContentType() { return contentType; }

    public long getSizeBytes() { return sizeBytes; }

    public String getAddedBy() { return addedBy; }

    public OffsetDateTime getAddedAt() { return addedAt; }
}
