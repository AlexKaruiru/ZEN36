/**
 * Identity and access (licence code "core", schema iam). Mirrors Zen36.Modules.Identity. Ported so far: sign-in (login,
 * refresh with rotation and reuse detection, logout, idle and session limits, lockout, password change with history,
 * forced change and expiry), /iam/me, security events. User and role administration is still .NET only.
 */
@org.springframework.modulith.ApplicationModule(displayName = "Identity and access")
package com.zen36.identity;
