package com.zen36.infrastructure.auditing;

import com.zen36.infrastructure.security.CurrentUser;
import jakarta.persistence.Column;
import jakarta.persistence.Id;
import jakarta.persistence.MappedSuperclass;
import jakarta.persistence.PrePersist;
import jakarta.persistence.PreUpdate;
import org.springframework.data.domain.Persistable;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import com.zen36.sharedkernel.Ids;
import java.util.UUID;

/** Id and who/when stamps, set on save like the .NET AuditSaveChangesInterceptor (always UTC). */
@MappedSuperclass
public abstract class AuditableEntity implements Persistable<UUID> {

    @Id
    @Column(name = "id", nullable = false)
    protected UUID id = Ids.newId();

    @Column(name = "created_by", nullable = false, length = 100)
    private String createdBy;

    @Column(name = "created_at", nullable = false)
    private OffsetDateTime createdAt;

    @Column(name = "modified_by", length = 100)
    private String modifiedBy;

    @Column(name = "modified_at")
    private OffsetDateTime modifiedAt;

    @Override
    public UUID getId() {
        return id;
    }

    /** Ids are set in code (version 7), so "new" means not saved yet: save() then inserts instead of merging. */
    @Override
    public boolean isNew() {
        return createdAt == null;
    }

    public String getCreatedBy() { return createdBy; }

    public OffsetDateTime getCreatedAt() { return createdAt; }
    /** When the record was last changed: what a checker sends back to say which version they looked at. */
    public OffsetDateTime changedAt() { return modifiedAt != null ? modifiedAt : createdAt; }

    /** The user who last changed the record in any way, deciding on it included. */
    public String lastChangedBy() { return modifiedBy != null ? modifiedBy : createdBy; }

    /** Marks a saved record as changed by the current user, also when none of its own columns changed. */
    protected void touch() {
        if (createdAt != null) {
            stampModified();
        }
    }

    @PrePersist
    void stampCreated() {
        createdBy = CurrentUser.userName();
        createdAt = OffsetDateTime.now(ZoneOffset.UTC);
    }

    @PreUpdate
    void stampModified() {
        modifiedBy = CurrentUser.userName();
        modifiedAt = OffsetDateTime.now(ZoneOffset.UTC);
    }
}
