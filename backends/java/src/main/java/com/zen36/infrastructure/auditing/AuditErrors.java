package com.zen36.infrastructure.auditing;

import com.zen36.sharedkernel.Error;

/** Same codes and messages as AuditErrors in .NET. */
public final class AuditErrors {

    private AuditErrors() { }

    public static final Error NO_USER = Error.rule("audit.no_user", "A signed-in user is required.");
    public static final Error NOT_OWNER = Error.rule("audit.not_owner", "You can only delete records you created.");
    public static final Error MAKER_CANNOT_CHECK = Error.rule("audit.maker_cannot_check", "The user who made the change cannot approve it.");

    public static final Error CHANGED_SINCE_SEEN = Error.conflict("audit.changed_since_seen",
        "The record was corrected after you opened it. Look at it again before you decide.");

    public static Error wrongStatus(ApprovalStatus status, String action) {
        return Error.conflict("audit.wrong_status", "Cannot " + action + " a record that is " + status + ".");
    }
}
