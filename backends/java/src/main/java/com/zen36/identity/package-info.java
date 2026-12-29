/**
 * Identity and access (licence code "core", schema iam). Mirrors Zen36.Modules.Identity. Level with it since 2026-12-29: sign-in (login,
 * refresh with rotation and reuse detection, logout, idle and session limits, lockout, password change with history,
 * forced change and expiry), /iam/me, security events, first administrator, users and roles with maker-checker, organisation
 * units with branch scope, company details, settings, notifications, the waiting list, mail to a folder, demo users. Other modules use only {@code contracts}.
 */
@org.springframework.modulith.ApplicationModule(displayName = "Identity and access")
package com.zen36.identity;
