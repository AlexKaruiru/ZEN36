package com.zen36.fixedassets.domain;


import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import jakarta.persistence.*;
import java.util.UUID;

/**
 * A fixed-assets record that becomes a ledger journal once approved. When the ledger refuses, the record stays Approved with postingError set
 * and can be posted again; the ledger's idempotency key makes a repeat post return the same journal.
 */
@MappedSuperclass
public abstract class FaDocument extends ApprovableEntity {

    public static final int POSTING_ERROR_MAX_LENGTH = 500;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "journal_id")
    private UUID journalId;

    @Column(name = "posting_error", length = 500)
    private String postingError;

    protected void setNumber(String value) { number = value; }

    public boolean isPosted() { return journalId != null; }

    public boolean isReadyToPost() { return isApproved() && !isPosted(); }

    /** Not rejected and not in the ledger yet: it still blocks other changes. */
    public boolean isOpen() { return getStatus() != ApprovalStatus.Rejected && !isPosted(); }

    public void markPosted(UUID journal) {
        if (!isReadyToPost()) {
            throw FaErrors.notPostable(number).toException();
        }
        journalId = journal;
        postingError = null;
    }

    public void markPostingFailed(String reason) {
        postingError = reason.length() > POSTING_ERROR_MAX_LENGTH ? reason.substring(0, POSTING_ERROR_MAX_LENGTH) : reason;
    }

    public String getNumber() { return number; }

    public UUID getJournalId() { return journalId; }

    public String getPostingError() { return postingError; }
}
