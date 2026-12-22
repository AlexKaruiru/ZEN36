package com.zen36.identity.application;

import com.zen36.sharedkernel.Error;

/** Same codes and messages as IdentityErrors in .NET. */
public final class IdentityErrors {

    private IdentityErrors() { }

    private static Error unauthorized(String code, String message) { return new Error(code, message, Error.Type.UNAUTHORIZED); }

    public static final Error INVALID_CREDENTIALS = unauthorized("iam.invalid_credentials", "User name or password is wrong.");
    public static final Error ACCOUNT_LOCKED = unauthorized("iam.account_locked", "The account is locked. Ask an administrator to unlock it.");
    public static final Error ACCOUNT_INACTIVE = unauthorized("iam.account_inactive", "The account is disabled or not approved yet.");
    public static final Error REFRESH_INVALID = unauthorized("iam.refresh_invalid", "The refresh token is not valid. Sign in again.");
    public static final Error SESSION_EXPIRED = unauthorized("iam.session_expired", "Session ended (inactive too long, or older than the session limit). Sign in again.");

    public static Error passwordReused(int history) { return Error.validation("iam.password_reused", "Use a password different from your last " + history + "."); }

    public static Error passwordWeak(String rules) {
        return Error.validation("iam.password_weak", "Passwords need " + rules + ", at most 128 characters, and must not contain the user name.");
    }
}
