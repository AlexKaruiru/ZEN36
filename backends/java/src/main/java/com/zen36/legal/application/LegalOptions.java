package com.zen36.legal.application;

import static com.zen36.sharedkernel.Checks.clean;

/**
 * zen36.legal.*, the same as "Legal" in .NET.
 *
 * @param feesExpenseAccountCode expense account for legal fees when a fee does not name one
 * @param currencyCode what a new contract's value starts with; the form may change it
 * @param reminderDays how far ahead the reminders look by default
 */
public record LegalOptions(String feesExpenseAccountCode, String currencyCode, Integer reminderDays) {

    static final int USUAL_DAYS = 30;

    public LegalOptions {
        feesExpenseAccountCode = clean(feesExpenseAccountCode);
        currencyCode = currencyCode == null ? "KES" : currencyCode;
        reminderDays = reminderDays == null ? USUAL_DAYS : reminderDays;
    }
}
