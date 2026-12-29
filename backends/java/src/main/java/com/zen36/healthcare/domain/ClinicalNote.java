package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.util.UUID;

/** A clinical note; kept as written (a correction is a new note). */
@Entity
@Table(name = "clinical_notes", schema = "hms")
public class ClinicalNote extends AuditableEntity {

    @Column(name = "visit_id", nullable = false)
    private UUID visitId;

    @Convert(converter = NoteKind.Column.class)
    @Column(name = "kind", nullable = false)
    private NoteKind kind;

    @Column(name = "text", nullable = false, length = 8000)
    private String text;

    @Column(name = "written_by", nullable = false, length = 100)
    private String writtenBy;

    @Column(name = "written_at", nullable = false)
    private OffsetDateTime writtenAt;

    protected ClinicalNote() { }

    public ClinicalNote(UUID visitId, NoteKind kind, String text, String by, OffsetDateTime at) {
        if (kind == null || unfit(text, 8000)) {
            throw HmsErrors.invalid("Note: a kind and 1 to 8000 characters.").toException();
        }
        this.visitId = visitId;
        this.kind = kind;
        this.text = text.strip();
        this.writtenBy = by;
        this.writtenAt = at;
    }

    public UUID getVisitId() { return visitId; }

    public NoteKind getKind() { return kind; }

    public String getText() { return text; }

    public String getWrittenBy() { return writtenBy; }

    public OffsetDateTime getWrittenAt() { return writtenAt; }
}
