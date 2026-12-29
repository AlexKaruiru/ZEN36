package com.zen36.edms.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.UUID;

/** A folder in the document tree. The path is kept for listing and breadcrumbs. */
@Entity
@Table(name = "folders", schema = "edms")
public class Folder extends AuditableEntity {

    @Column(name = "parent_id")
    private UUID parentId;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    /** "/Finance/Invoices" style, max 1000. */
    @Column(name = "path", nullable = false, length = 1000)
    private String path;

    protected Folder() { }

    /** parent null: at the top. */
    public Folder(String name, Folder parent) {
        var wanted = name == null ? "" : name.strip();
        var full = (parent == null ? "" : parent.path) + "/" + wanted;
        if (wanted.isEmpty() || wanted.length() > 200 || wanted.contains("/") || wanted.contains("\\") || full.length() > 1000) {
            throw EdmsErrors.NAME_INVALID.toException();
        }
        this.parentId = parent == null ? null : parent.getId();
        this.name = wanted;
        this.path = full;
    }

    public UUID getParentId() { return parentId; }

    public String getName() { return name; }

    public String getPath() { return path; }
}
