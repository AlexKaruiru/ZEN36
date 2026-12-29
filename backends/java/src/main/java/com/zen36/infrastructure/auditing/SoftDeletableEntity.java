package com.zen36.infrastructure.auditing;

import com.zen36.infrastructure.security.CurrentUser;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/** Audit stamps + soft delete: a deleted record stays in the database, nobody sees it any more. Entities add {@code @SQLRestriction("is_deleted = false")} themselves. */
@MappedSuperclass
public abstract class SoftDeletableEntity extends AuditableEntity {

    /** A senior role that may delete records created by others. */
    public static final String DELETE_ANY = "core.records.delete_any";

    @Column(name = "is_deleted", nullable = false)
    private boolean isDeleted;

    @Column(name = "deleted_by", length = 100)
    private String deletedBy;

    @Column(name = "deleted_at")
    private OffsetDateTime deletedAt;

    public boolean isDeleted() { return isDeleted; }

    /** Only the creator may delete, unless they hold {@link #DELETE_ANY}. */
    public boolean mayDelete() { return CurrentUser.get().has(DELETE_ANY) || CurrentUser.userName().equalsIgnoreCase(getCreatedBy()); }

    protected void hide() {
        isDeleted = true;
        deletedBy = CurrentUser.userName();
        deletedAt = OffsetDateTime.now(ZoneOffset.UTC);
    }
}
