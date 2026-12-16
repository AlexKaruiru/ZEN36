using Zen36.SharedKernel;

namespace Zen36.Modules.Ledger.Domain;

public static class LedgerErrors
{
    public static readonly Error AccountCodeRequired = Error.Validation("ledger.account_code_required", "Account code is required.");
    public static readonly Error AccountNameRequired = Error.Validation("ledger.account_name_required", "Account name is required.");
    public static readonly Error JournalTooFewLines = Error.Rule("ledger.journal_too_few_lines", "A journal needs at least two lines.");
    public static readonly Error JournalZeroTotal = Error.Rule("ledger.journal_zero_total", "A journal must move a non-zero amount.");
    public static readonly Error JournalNotFound = Error.NotFound("ledger.journal_not_found", "Journal not found.");
    public static readonly Error JournalAlreadyReversed = Error.Conflict("ledger.journal_already_reversed", "This journal has already been reversed.");

    public static readonly Error PeriodCodeRequired = Error.Validation("ledger.period_code_required", "Period code is required.");
    public static readonly Error PeriodDatesInvalid = Error.Validation("ledger.period_dates_invalid", "The end date may not be before the start date.");
    public static readonly Error PeriodNotFound = Error.NotFound("ledger.period_not_found", "Fiscal period not found.");

    public static readonly Error PeriodSavedConcurrently = Error.Conflict(
        "ledger.period_conflict", "Another user just saved a period with the same code or overlapping dates. Reload and try again.");

    public static readonly Error RuleCodeInvalid = Error.Validation("ledger.rule_code_invalid", "Rule code must be lower-case words separated by dots, e.g. sales.invoice (max 50).");
    public static readonly Error RuleDescriptionRequired = Error.Validation("ledger.rule_description_required", "Rule description is required.");
    public static readonly Error RuleNeedsBothSides = Error.Validation("ledger.rule_needs_both_sides", "A posting rule needs at least one debit line and one credit line.");

    public static Error RuleLineInvalid(int lineNo) =>
        Error.Validation("ledger.rule_line_invalid", $"Rule line {lineNo}: account code is required and the amount key must be lower-case letters, digits or _ (max 30).");

    public static Error RuleNotFound(string code) => Error.NotFound("ledger.rule_not_found", $"Posting rule '{code}' not found.");

    public static Error RuleCodeTaken(string code) => Error.Conflict("ledger.rule_code_taken", $"Posting rule '{code}' already exists.");

    public static Error RuleNotApproved(string code, SharedKernel.Auditing.ApprovalStatus status) =>
        Error.Rule("ledger.rule_not_approved", $"Posting rule '{code}' is {status}; only approved rules can post.");

    public static Error RuleAmountUnknown(string code, string key) => Error.Rule("ledger.rule_amount_unknown", $"Posting rule '{code}' has no amount '{key}'.");

    public static Error RuleAmountMissing(string code, string key) => Error.Rule("ledger.rule_amount_missing", $"Posting rule '{code}' needs amount '{key}'.");

    public static Error RuleAmountNegative(string key) => Error.Rule("ledger.rule_amount_negative", $"Amount '{key}' may not be negative.");

    public static Error PeriodCodeTaken(string code) => Error.Conflict("ledger.period_code_taken", $"Period code '{code}' already exists.");

    public static Error PeriodOverlaps(string other) => Error.Conflict("ledger.period_overlaps", $"The dates overlap period '{other}'.");

    public static Error PeriodAlreadyClosed(string code) => Error.Conflict("ledger.period_already_closed", $"Period '{code}' is already closed.");

    public static Error PeriodAlreadyOpen(string code) => Error.Conflict("ledger.period_already_open", $"Period '{code}' is already open.");

    public static Error PeriodClosed(string code, DateOnly date) =>
        Error.Rule("ledger.period_closed", $"{date:yyyy-MM-dd} falls in closed period '{code}'. Reopen it or use a date in an open period.");

    public static Error AccountCodeTaken(string code) => Error.Conflict("ledger.account_code_taken", $"Account code '{code}' already exists.");

    public static Error LineAmountInvalid(int lineNo) =>
        Error.Rule("ledger.line_amount_invalid", $"Line {lineNo}: exactly one of debit or credit must be above zero, with at most 4 decimals.");

    public static Error JournalUnbalanced(decimal debit, decimal credit) =>
        Error.Rule("ledger.journal_unbalanced", $"Total debits ({debit}) must equal total credits ({credit}).");

    public static Error AccountNotFound(string key) => Error.Rule("ledger.account_not_found", $"Account '{key}' does not exist.");

    public static Error AccountInactive(string code) => Error.Rule("ledger.account_inactive", $"Account '{code}' is inactive.");
}
