package com.zen36.banking.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

/**
 * zen36.banking.*, the same as "Banking" in .NET.
 *
 * @param systemName shown in messages, e.g. the core banking product name
 * @param defaultCoreBranch core branch for staff whose department does not lead to a mapped branch; empty: such staff are reported, not given access
 */
public record BankingOptions(String systemName, String defaultCoreBranch, Gateway gateway) {

    private static final int USUAL_ATTEMPTS = 5;
    private static final int MOST_ATTEMPTS = 50;

    /**
     * @param mode Off (nothing sent) or Simulate (every change succeeds, ids SIM-staff); a real adapter per core banking product replaces it
     * @param maxAttempts a failed request is sent again by "process" until it has this many attempts
     */
    public record Gateway(String mode, Integer maxAttempts) {
        public Gateway {
            mode = mode == null ? "Off" : mode;
            maxAttempts = maxAttempts == null || maxAttempts < 1 || maxAttempts > MOST_ATTEMPTS ? USUAL_ATTEMPTS : maxAttempts;
        }
    }

    public BankingOptions {
        systemName = systemName == null ? "Core banking" : systemName;
        defaultCoreBranch = clean(defaultCoreBranch) == null ? null : code(defaultCoreBranch);
        gateway = gateway == null ? new Gateway(null, null) : gateway;
    }
}
