package com.zen36.banking.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Error;
import jakarta.persistence.*;
import java.time.OffsetDateTime;

/** A change to a staff member's core banking user. Creates, changes and enables need a second person's approval; disables are approved at once so a leaver loses
 * access the same day. Approved requests are sent through the gateway. */
@Entity
@Table(name = "access_requests", schema = "bnk")
public class AccessRequest extends AuditableEntity {

    private static final int LONGEST_ERROR = 500;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Convert(converter = AccessKind.Column.class)
    @Column(name = "kind", nullable = false)
    private AccessKind kind;

    @Convert(converter = AccessReason.Column.class)
    @Column(name = "reason", nullable = false)
    private AccessReason reason;

    @Column(name = "staff_code", nullable = false, length = 30)
    private String staffCode;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "core_branch_code", nullable = false, length = 20)
    private String coreBranchCode;

    @Column(name = "roles", nullable = false, length = 700)
    private String roles;

    @Column(name = "note", length = 300)
    private String note;

    @Convert(converter = AccessStatus.Column.class)
    @Column(name = "status", nullable = false)
    private AccessStatus status = AccessStatus.PendingApproval;

    @Column(name = "requested_by", nullable = false, length = 100)
    private String requestedBy;

    @Column(name = "approved_by", length = 100)
    private String approvedBy;

    @Column(name = "attempts", nullable = false)
    private int attempts;

    @Column(name = "last_error", length = 500)
    private String lastError;

    @Column(name = "core_user_id", length = 50)
    private String coreUserId;

    @Column(name = "completed_at")
    private OffsetDateTime completedAt;

    protected AccessRequest() { }

    /** The user in core banking as it should be. */
    public record Target(String staffCode, String name, String coreBranchCode, String roles) { }

    public AccessRequest(String number, AccessKind kind, AccessReason reason, Target target, String note, String by) {
        if (longer(clean(note), 300) || unfit(target.name(), 200)) {
            throw BnkErrors.invalid("Kind, reason and name are required; note up to 300.").toException();
        }
        this.number = number;
        this.kind = kind;
        this.reason = reason;
        staffCode = target.staffCode();
        name = target.name().trim();
        coreBranchCode = target.coreBranchCode();
        roles = target.roles();
        this.note = clean(note);
        requestedBy = by;
        if (kind == AccessKind.Disable) {
            status = AccessStatus.Approved;
            approvedBy = by;
        }
    }

    public void approve(String by) {
        check(status == AccessStatus.PendingApproval);
        if (requestedBy.equalsIgnoreCase(by)) {
            throw Error.forbidden("bnk.same_person", "A request is approved by someone other than who raised it.").toException();
        }
        status = AccessStatus.Approved;
        approvedBy = by;
    }

    public void reject(String by, String why) {
        if (kind == AccessKind.Disable) {
            throw BnkErrors.rule("disable_stays", "A disable is not rejected: fix the cause and retry it.").toException();
        }
        check(status == AccessStatus.PendingApproval || status == AccessStatus.Failed);
        if (unfit(why, 300)) {
            throw BnkErrors.invalid("A reason (up to 300) is required.").toException();
        }
        status = AccessStatus.Rejected;
        approvedBy = by;
        lastError = why.trim();
    }

    /** Sends a failed request once more, also after its last automatic attempt; a disable that failed has no other way out. */
    public void retry() {
        check(status == AccessStatus.Failed);
        status = AccessStatus.Approved;
    }

    private void check(boolean allowed) {
        if (!allowed) {
            throw BnkErrors.rule("request_state", "Request " + number + " is " + status + ".").toException();
        }
    }

    public void succeeded(String userId, OffsetDateTime at) {
        status = AccessStatus.Done;
        coreUserId = userId;
        completedAt = at;
        lastError = null;
        attempts++;
    }

    /** The staff member left: a pending create, change or enable is dropped (the disable replaces it). */
    public void superseded() {
        status = AccessStatus.Rejected;
        lastError = "Superseded: the staff member left.";
    }

    public void failedWith(String error) {
        status = AccessStatus.Failed;
        lastError = error.length() > LONGEST_ERROR ? error.substring(0, LONGEST_ERROR) : error;
        attempts++;
    }

    public String getNumber() { return number; }

    public AccessKind getKind() { return kind; }

    public AccessReason getReason() { return reason; }

    public String getStaffCode() { return staffCode; }

    public String getName() { return name; }

    public String getCoreBranchCode() { return coreBranchCode; }

    public String getRoles() { return roles; }

    public String getNote() { return note; }

    public AccessStatus getStatus() { return status; }

    public String getRequestedBy() { return requestedBy; }

    public String getApprovedBy() { return approvedBy; }

    public int getAttempts() { return attempts; }

    public String getLastError() { return lastError; }

    public String getCoreUserId() { return coreUserId; }

    public OffsetDateTime getCompletedAt() { return completedAt; }
}
