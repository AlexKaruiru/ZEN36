package com.zen36.infrastructure.auditing;

import java.time.Duration;
import jakarta.persistence.Column;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.MappedSuperclass;
import jakarta.persistence.PrePersist;
import com.zen36.infrastructure.security.CurrentUser;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;

/**
 * Audit stamps + soft delete + maker-checker, like ApprovableEntity in .NET: a change leaves the record Pending until a
 * different user approves, rejects or returns it. Entities add {@code @SQLRestriction("is_deleted = false")} themselves.
 */
@MappedSuperclass
public abstract class ApprovableEntity extends AuditableEntity {

    public static final int REMARKS_MAX_LENGTH = 500;

    @Column(name = "is_deleted", nullable = false)
    private boolean isDeleted;

    @Column(name = "deleted_by", length = 100)
    private String deletedBy;

    @Column(name = "deleted_at")
    private OffsetDateTime deletedAt;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private ApprovalStatus status = ApprovalStatus.Pending;

    /** Who entered what waits for approval: set when added or edited, not by other changes. Null on old decided records. */
    @Column(name = "maker", length = 100)
    private String maker;

    @Column(name = "verified_by", length = 100)
    private String verifiedBy;

    @Column(name = "verified_at")
    private OffsetDateTime verifiedAt;

    @Column(name = "verifier_remarks", length = REMARKS_MAX_LENGTH)
    private String verifierRemarks;

    public boolean isDeleted() { return isDeleted; }
    public ApprovalStatus getStatus() { return status; }
    public boolean isApproved() { return status == ApprovalStatus.Approved; }
    /** Somebody still has to decide on it; not so for what was cancelled while it waited. */
    public boolean needsDecision() { return status == ApprovalStatus.Pending; }
    public String getMaker() { return maker; }
    public String getVerifiedBy() { return verifiedBy; }
    public OffsetDateTime getVerifiedAt() { return verifiedAt; }
    public String getVerifierRemarks() { return verifierRemarks; }

    /**
     * Call from every domain method that edits the record: an edit needs approval again, and the editor becomes the maker
     * even when only child rows changed (the record's own columns would then look unchanged to the save stamps).
     */
    protected void markEdited() {
        status = ApprovalStatus.Pending;
        verifiedBy = null;
        verifiedAt = null;
        verifierRemarks = null;
        touch();
        if (!isNew()) {
            stampMaker();
        }
    }

    @PrePersist
    void stampMaker() { maker = CurrentUser.userName(); }

    public void approve(String checker, String remarks) { approve(checker, remarks, null); }

    public void reject(String checker, String remarks) { reject(checker, remarks, null); }

    /** seen: the {@link #changedAt} the checker looked at; refused when the record was corrected since. Null: not checked. */
    public void approve(String checker, String remarks, OffsetDateTime seen) { decide(ApprovalStatus.Approved, checker, remarks, seen); }

    public void reject(String checker, String remarks, OffsetDateTime seen) { decide(ApprovalStatus.Rejected, checker, remarks, seen); }

    /** A document is corrected only while it waits for approval; decided ones stay as they are. */
    protected void checkCanCorrect() {
        if (status != ApprovalStatus.Pending && status != ApprovalStatus.Returned) {
            throw AuditErrors.wrongStatus(status, "correct").toException();
        }
    }

    /** Send back to the maker for changes. */
    public void sendBack(String checker, String remarks) { decide(ApprovalStatus.Returned, checker, remarks, null); }

    /** For records that skip maker-checker; the reason is kept in the remarks so the record explains itself. */
    public void autoApprove(String userName, String reason) {
        status = ApprovalStatus.Approved;
        verifiedBy = userName;
        verifiedAt = OffsetDateTime.now(ZoneOffset.UTC);
        verifierRemarks = cap(reason);
    }

    private void decide(ApprovalStatus outcome, String checker, String remarks, OffsetDateTime seen) {
        if (status != ApprovalStatus.Pending) {
            throw AuditErrors.wrongStatus(status, outcome.name().toLowerCase()).toException();
        }
        if (checker == null || checker.isBlank()) {
            throw AuditErrors.NO_USER.toException();
        }
        // Both: whoever entered the change, also when someone else touched the record since, and that someone else.
        if (checker.equalsIgnoreCase(maker) || checker.equalsIgnoreCase(lastChangedBy())) {
            throw AuditErrors.MAKER_CANNOT_CHECK.toException();
        }
        // The database keeps microseconds: a difference below that is no change.
        if (seen != null && Duration.between(changedAt(), seen).abs().compareTo(Duration.ofNanos(1_000)) >= 0) {
            throw AuditErrors.CHANGED_SINCE_SEEN.toException();
        }
        status = outcome;
        verifiedBy = checker;
        verifiedAt = OffsetDateTime.now(ZoneOffset.UTC);
        verifierRemarks = cap(remarks);
    }

    /** Taken back while it still waits: the row stays, nobody sees it any more. */
    public void withdraw() {
        checkCanCorrect();
        isDeleted = true;
        deletedBy = CurrentUser.userName();
        deletedAt = OffsetDateTime.now(ZoneOffset.UTC);
    }

    private static String cap(String remarks) {
        return remarks != null && remarks.length() > REMARKS_MAX_LENGTH ? remarks.substring(0, REMARKS_MAX_LENGTH) : remarks;
    }
}
