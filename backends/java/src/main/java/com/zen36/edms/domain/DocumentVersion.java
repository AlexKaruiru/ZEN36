package com.zen36.edms.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;

/** One immutable file. The bytes live in the content store under its SHA-256 (identical files are stored once). */
@Entity
@Table(name = "document_versions", schema = "edms")
public class DocumentVersion extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "document_id", nullable = false)
    private Document parent;

    @Column(name = "version_no", nullable = false)
    private int versionNo;

    @Column(name = "file_name", nullable = false, length = 255)
    private String fileName;

    @Column(name = "content_type", nullable = false, length = 100)
    private String contentType;

    @Column(name = "size_bytes", nullable = false)
    private long sizeBytes;

    /** Lower-case hex. */
    @JdbcTypeCode(SqlTypes.CHAR)
    @Column(name = "sha256", nullable = false, length = 64)
    private String sha256;

    @Column(name = "comment", length = 500)
    private String comment;

    protected DocumentVersion() { }

    DocumentVersion(Document parent, int versionNo, String fileName, StoredFile file, String comment) {
        this.parent = parent;
        this.versionNo = versionNo;
        this.fileName = fileName;
        this.contentType = file.contentType();
        this.sizeBytes = file.sizeBytes();
        this.sha256 = file.sha256();
        this.comment = comment;
    }

    public int getVersionNo() { return versionNo; }

    public String getFileName() { return fileName; }

    public String getContentType() { return contentType; }

    public long getSizeBytes() { return sizeBytes; }

    public String getSha256() { return sha256; }

    public String getComment() { return comment; }
}
