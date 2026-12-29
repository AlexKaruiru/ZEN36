package com.zen36.edms.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** Attaches a document to a record in any module (e.g. "proc", "proc.purchase_order", the order id). */
@Entity
@Table(name = "document_links", schema = "edms")
public class DocumentLink extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "document_id", nullable = false)
    private Document parent;

    @Column(name = "module", nullable = false, length = 20)
    private String module;

    @Column(name = "record_type", nullable = false, length = 50)
    private String recordType;

    @Column(name = "record_id", nullable = false, length = 100)
    private String recordId;

    protected DocumentLink() { }

    DocumentLink(Document parent, String module, String recordType, String recordId) {
        this.parent = parent;
        this.module = module;
        this.recordType = recordType;
        this.recordId = recordId;
    }

    boolean isFor(String wantedModule, String type, String record) { return module.equals(wantedModule) && recordType.equals(type) && recordId.equals(record); }

    public String getModule() { return module; }

    public String getRecordType() { return recordType; }

    public String getRecordId() { return recordId; }
}
