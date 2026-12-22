package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;

/** Same codes and messages as LedgerErrors in .NET. */
public final class LedgerErrors {

    private LedgerErrors() { }

    public static final Error ACCOUNT_CODE_REQUIRED = Error.validation("ledger.account_code_required", "Account code is required.");
    public static final Error ACCOUNT_NAME_REQUIRED = Error.validation("ledger.account_name_required", "Account name is required.");
    public static final Error JOURNAL_TOO_FEW_LINES = Error.rule("ledger.journal_too_few_lines", "A journal needs at least two lines.");
    public static final Error JOURNAL_ZERO_TOTAL = Error.rule("ledger.journal_zero_total", "A journal must move a non-zero amount.");
    public static final Error JOURNAL_NOT_FOUND = Error.notFound("ledger.journal_not_found", "Journal not found.");
    public static final Error JOURNAL_ALREADY_REVERSED = Error.conflict("ledger.journal_already_reversed", "This journal has already been reversed.");
    public static final Error PERIOD_CODE_REQUIRED = Error.validation("ledger.period_code_required", "Period code is required.");
    public static final Error PERIOD_DATES_INVALID = Error.validation("ledger.period_dates_invalid", "The end date may not be before the start date.");
    public static final Error PERIOD_NOT_FOUND = Error.notFound("ledger.period_not_found", "Fiscal period not found.");

    public static Error periodCodeTaken(String code) { return Error.conflict("ledger.period_code_taken", "Period code '" + code + "' already exists."); }

    public static Error periodOverlaps(String other) { return Error.conflict("ledger.period_overlaps", "The dates overlap period '" + other + "'."); }

    public static Error periodAlreadyClosed(String code) { return Error.conflict("ledger.period_already_closed", "Period '" + code + "' is already closed."); }

    public static Error periodAlreadyOpen(String code) { return Error.conflict("ledger.period_already_open", "Period '" + code + "' is already open."); }

    public static Error periodClosed(String code, LocalDate date) {
        return Error.rule("ledger.period_closed", date + " falls in closed period '" + code + "'. Reopen it or use a date in an open period.");
    }

    public static Error accountCodeTaken(String code) { return Error.conflict("ledger.account_code_taken", "Account code '" + code + "' already exists."); }

    public static Error lineAmountInvalid(int lineNo) {
        return Error.rule("ledger.line_amount_invalid", "Line " + lineNo + ": exactly one of debit or credit must be above zero, with at most 4 decimals.");
    }

    public static Error journalUnbalanced(BigDecimal debit, BigDecimal credit) {
        return Error.rule("ledger.journal_unbalanced", "Total debits (" + debit.stripTrailingZeros().toPlainString() + ") must equal total credits ("
            + credit.stripTrailingZeros().toPlainString() + ").");
    }

    public static Error accountNotFound(String key) { return Error.rule("ledger.account_not_found", "Account '" + key + "' does not exist."); }

    public static Error accountInactive(String code) { return Error.rule("ledger.account_inactive", "Account '" + code + "' is inactive."); }
}
