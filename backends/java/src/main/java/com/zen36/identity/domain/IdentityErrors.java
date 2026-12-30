package com.zen36.identity.domain;

import com.zen36.sharedkernel.Error;
import java.util.List;
import java.util.UUID;

/** Same codes and messages as IdentityErrors in .NET. */
public final class IdentityErrors {

    public static final Error NO_COMPANY = Error.rule("iam.no_company", "Add the company to the organisation first.");
    public static final Error MAIL_NOT_SET_UP = Error.validation("iam.mail_not_set_up", "Mail is not set up on the server yet.");
    public static final Error MAIL_NOT_FAILED = Error.conflict("iam.mail_not_failed", "Only a message that failed can be sent again.");
    public static final Error SETTINGS_EMPTY = Error.validation("iam.settings_empty", "Give at least one change, and each setting once.");
    public static final Error SETTINGS_BUSY = Error.conflict("iam.settings_busy", "Someone else changed the same setting just now. Look at it again.");
    public static final Error NOTIFICATION_DELIVERY = Error.validation("iam.notification_delivery", "Choose Off, App or AppAndMail.");

    public static final Error APP_INVALID = Error.validation("iam.app_invalid",
        "An app needs a code of 2 to 30 letters, digits, _ or -, a name of at most 100, a contact of at most 200 and 1 to 6000 requests a minute.");
    public static final Error APP_ROLE_TOO_WIDE = Error.validation("iam.app_role_too_wide",
        "An app cannot have a role that may do everything. Make a role with only what it needs.");
    public static final Error APP_NOT_APPROVED = Error.rule("iam.app_not_approved", "Someone else must approve the app before it gets a key.");
    public static final Error APP_TOO_MANY_KEYS = Error.rule("iam.app_too_many_keys", "Two keys work already. Withdraw one first.");
    public static final Error APP_KEY_DAYS = Error.validation("iam.app_key_days", "A key works for 1 to 730 days.");

    private IdentityErrors() { }

    public static Error appAddress(String value) {
        return Error.validation("iam.app_address_invalid", value + " is not an address or range, such as 41.90.1.7 or 10.0.0.0/8 (at most 20).");
    }

    public static Error appNotFound(UUID id) { return Error.notFound("iam.app_not_found", "App " + id + " was not found."); }

    public static Error appKeyNotFound(UUID id) { return Error.notFound("iam.app_key_not_found", "Key " + id + " was not found."); }

    public static Error appExists(String code) { return Error.conflict("iam.app_exists", "App " + code + " already exists."); }

    public static Error companyInvalid(String why) { return Error.validation("iam.company_invalid", why); }

    public static Error mailInvalid(String why) { return Error.validation("iam.mail_invalid", why); }

    public static Error mailNotFound(UUID id) { return Error.notFound("iam.mail_not_found", "Message " + id + " was not found."); }

    public static Error settingUnknown(String key) { return Error.validation("iam.setting_unknown", key + " cannot be changed here."); }

    public static Error settingInvalid(String key, String why) { return Error.validation("iam.setting_invalid", key + ": " + why); }

    public static Error settingChangeNotFound(UUID id) { return Error.notFound("iam.setting_change_not_found", "Setting change " + id + " was not found."); }

    public static final Error INVALID_CREDENTIALS = Error.unauthorized("iam.invalid_credentials", "User name or password is wrong.");
    public static final Error ACCOUNT_LOCKED = Error.unauthorized("iam.account_locked", "The account is locked. Ask an administrator to unlock it.");
    public static final Error HOOK_INVALID = Error.validation("iam.hook_invalid",
        "A webhook needs a name of at most 100 characters and a list to fill; the list cannot change later.");
    public static final Error HOOK_TOO_MANY = Error.rule("iam.hook_too_many", "An app has at most " + ImportHook.MAX_PER_APP + " webhooks.");
    public static final Error HOOK_BODY = Error.validation("iam.hook_body", "Send JSON of at most 1 MB.");
    public static final Error HOOK_KEY = Error.validation("iam.hook_key", "The Idempotency-Key is at most 100 characters.");
    public static final Error HOOK_LIST_FORBIDDEN = Error.forbidden("iam.hook_list_forbidden", "You may not add records to this list.");
    public static final Error HOOK_NOT_WAITING = Error.rule("iam.hook_not_waiting", "This delivery is saved, dismissed or being worked on.");

    public static Error hookNotAllowed(String permission) {
        return Error.rule("iam.hook_not_allowed", "The role of this app does not have " + permission + ", so it cannot fill this list.");
    }

    public static Error hookField(String why) { return Error.validation("iam.hook_field", why); }

    public static Error hookNotFound(UUID id) { return Error.notFound("iam.hook_not_found", "Webhook " + id + " was not found."); }

    public static Error hookDeliveryNotFound(UUID id) { return Error.notFound("iam.hook_delivery_not_found", "Delivery " + id + " was not found."); }

    public static final Error ACCOUNT_CLOSED = Error.unauthorized("iam.account_closed", "This account is closed while you do not work here. Ask HR.");
    public static final Error ACCOUNT_INACTIVE = Error.unauthorized("iam.account_inactive", "The account is disabled or not approved yet.");
    public static final Error REFRESH_INVALID = Error.unauthorized("iam.refresh_invalid", "The refresh token is not valid. Sign in again.");
    public static final Error SESSION_EXPIRED = Error.unauthorized("iam.session_expired", "Session ended (inactive too long, or older than the session limit). Sign in again.");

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
