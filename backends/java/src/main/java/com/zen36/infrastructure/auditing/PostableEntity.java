package com.zen36.infrastructure.auditing;

import jakarta.persistence.Column;
import jakarta.persistence.MappedSuperclass;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/** Booked in other modules once approved. When one of them refuses, the reason is kept here and it can be posted again. */
@MappedSuperclass
public abstract class PostableEntity extends ApprovableEntity {

    private static final int POSTING_ERROR_MAX_LENGTH = 500;

    /** Stock document that inventory made of it (SR-... or SI-...), when stock moved. */
    @Column(name = "stock_document_number", length = 20)
    private String stockDocumentNumber;

    @Column(name = "posted_at")
    private OffsetDateTime postedAt;

    @Column(name = "posting_error", length = 500)
    private String postingError;

    public boolean isPosted() { return postedAt != null; }

    public boolean isReadyToPost() { return isApproved() && !isPosted(); }

    public void markPosted(String stockDocument) {
        stockDocumentNumber = stockDocument;
        postedAt = OffsetDateTime.now(ZoneOffset.UTC);
        postingError = null;
    }

    public void markPostingFailed(String reason) { postingError = reason.length() > POSTING_ERROR_MAX_LENGTH ? reason.substring(0, POSTING_ERROR_MAX_LENGTH) : reason; }

    /** Unique per document and the same on every try, so other modules book it once: "proc:grn:&lt;id&gt;". */
    protected String sourceKey(String prefix) { return prefix + getId().toString().replace("-", ""); }

    public String getStockDocumentNumber() { return stockDocumentNumber; }

    public OffsetDateTime getPostedAt() { return postedAt; }

    public String getPostingError() { return postingError; }
}
