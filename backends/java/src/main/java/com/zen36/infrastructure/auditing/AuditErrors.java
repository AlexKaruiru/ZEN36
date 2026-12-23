package com.zen36.infrastructure.auditing;

import com.zen36.sharedkernel.Error;

/** Same codes and messages as AuditErrors in .NET. */
public final class AuditErrors {

    private AuditErrors() { }

    public static final Error NO_USER = Error.rule("audit.no_user", "A signed-in user is required.");
    public static final Error MAKER_CANNOT_CHECK = Error.rule("audit.maker_cannot_check", "The user who made the change cannot approve it.");

    public static Error wrongStatus(ApprovalStatus status, String action) {
        return Error.conflict("audit.wrong_status", "Cannot " + action + " a record that is " + status + ".");
    }
}
