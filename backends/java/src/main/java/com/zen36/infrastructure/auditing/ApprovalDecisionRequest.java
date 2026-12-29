package com.zen36.infrastructure.auditing;

import com.zen36.infrastructure.security.CurrentUser;
import java.time.OffsetDateTime;

/** Body of approve and reject; may be missing. changedAt: of the record as the checker saw it; refused when it was corrected since. Null: not checked. */
public record ApprovalDecisionRequest(String remarks, OffsetDateTime changedAt) {

    private static final ApprovalDecisionRequest NONE = new ApprovalDecisionRequest(null, null);

    public static void approve(ApprovableEntity record, ApprovalDecisionRequest decision) {
        var d = decision == null ? NONE : decision;
        record.approve(CurrentUser.userName(), d.remarks, d.changedAt);
    }

    public static void reject(ApprovableEntity record, ApprovalDecisionRequest decision) {
        var d = decision == null ? NONE : decision;
        record.reject(CurrentUser.userName(), d.remarks, d.changedAt);
    }
}
