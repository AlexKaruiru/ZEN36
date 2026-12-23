package com.zen36.identity.domain;

import com.zen36.sharedkernel.Error;
import java.util.List;
import java.util.UUID;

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

    public static final Error TEXT_INVALID = Error.validation("iam.text_invalid",
        "User names 3 to 50 characters (letters, digits, . _ -); role codes 2 to 30 (letters, digits, _ -); names 1 to 100; valid e-mail.");
    public static final Error BOOTSTRAP_CLOSED = Error.rule("iam.bootstrap_closed",
        "Set-up is closed: users exist, or Iam:BootstrapToken is not set or does not match.");
    public static final Error CANNOT_APPROVE_SELF = Error.rule("iam.cannot_approve_self", "Nobody approves changes to their own account.");
    public static final Error NO_ROLES = Error.validation("iam.no_roles", "Give at least one role.");

    public static Error userNotFound(UUID id) { return Error.notFound("iam.user_not_found", "User " + id + " was not found."); }

    public static Error userExists(String userName) { return Error.conflict("iam.user_exists", "User name or e-mail " + userName + " is already used."); }

    public static Error roleNotFound(String what) { return Error.notFound("iam.role_not_found", "Role " + what + " was not found."); }

    public static Error roleExists(String code) { return Error.conflict("iam.role_exists", "Role " + code + " already exists."); }

    public static Error permissionsUnknown(List<String> names) {
        return Error.validation("iam.permissions_unknown", "Unknown permissions (or their module is switched off): " + String.join(", ", names) + ".");
    }

    // Organisation units (OrganisationErrors in .NET).
    public static final Error ORG_UNIT_HAS_CHILDREN = Error.rule("iam.org_unit_has_children", "Switch off the units under it first.");
    public static final Error ONE_COMPANY = Error.rule("iam.one_company", "There is already a company; add branches and departments under it.");
    public static final Error BRANCHES_OFF = Error.rule("iam.branches_off", "Branches are switched off for this client (Iam:Branches).");

    public static Error orgUnitInvalid(String message) { return Error.validation("iam.org_unit_invalid", message); }

    public static Error orgUnitNotFound(String code) { return Error.notFound("iam.org_unit_not_found", "Organisation unit '" + code + "' not found."); }

    public static Error orgUnitExists(String code) { return Error.conflict("iam.org_unit_exists", "Organisation unit '" + code + "' already exists."); }

    public static Error orgUnitsUnknown(List<String> codes) {
        return Error.validation("iam.org_units_unknown", "Unknown or switched-off units: " + String.join(", ", codes) + ".");
    }
}
