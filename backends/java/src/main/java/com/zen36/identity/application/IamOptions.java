package com.zen36.identity.application;

import org.springframework.boot.context.properties.ConfigurationProperties;

/** zen36.iam.*, the same settings and defaults as Iam:* in .NET. */
@ConfigurationProperties("zen36.iam")
public record IamOptions(
    Integer accessTokenMinutes, Integer refreshTokenDays, Integer maxFailedLogins, Integer passwordMinLength, Boolean passwordRequireLetter,
    Boolean passwordRequireDigit, Boolean passwordRequireUppercase, Boolean passwordRequireLowercase, Boolean passwordRequireSymbol,
    Integer idleTimeoutMinutes, Integer sessionMaxHours, Integer passwordHistory, Integer passwordExpiryDays, Integer passwordHashIterations,
    Boolean branches, String bootstrapToken) {

    public IamOptions {
        accessTokenMinutes = accessTokenMinutes == null ? 15 : accessTokenMinutes;
        refreshTokenDays = refreshTokenDays == null ? 7 : refreshTokenDays;
        maxFailedLogins = maxFailedLogins == null ? 3 : maxFailedLogins;
        passwordMinLength = passwordMinLength == null ? 10 : passwordMinLength;
        passwordRequireLetter = passwordRequireLetter == null || passwordRequireLetter;
        passwordRequireDigit = passwordRequireDigit == null || passwordRequireDigit;
        passwordRequireUppercase = passwordRequireUppercase != null && passwordRequireUppercase;
        passwordRequireLowercase = passwordRequireLowercase != null && passwordRequireLowercase;
        passwordRequireSymbol = passwordRequireSymbol != null && passwordRequireSymbol;
        idleTimeoutMinutes = idleTimeoutMinutes == null ? 30 : idleTimeoutMinutes;
        sessionMaxHours = sessionMaxHours == null ? 12 : sessionMaxHours;
        passwordHistory = passwordHistory == null ? 3 : passwordHistory;
        passwordExpiryDays = passwordExpiryDays == null ? 90 : passwordExpiryDays;
        branches = branches != null && branches;
        bootstrapToken = bootstrapToken == null ? "" : bootstrapToken;
        passwordHashIterations = passwordHashIterations == null ? 600_000 : passwordHashIterations;
    }
}
