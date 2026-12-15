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

    public static Error AccountCodeTaken(string code) => Error.Conflict("ledger.account_code_taken", $"Account code '{code}' already exists.");

    public static Error LineAmountInvalid(int lineNo) =>
        Error.Rule("ledger.line_amount_invalid", $"Line {lineNo}: exactly one of debit or credit must be above zero, with at most 4 decimals.");

    public static Error JournalUnbalanced(decimal debit, decimal credit) =>
        Error.Rule("ledger.journal_unbalanced", $"Total debits ({debit}) must equal total credits ({credit}).");

    public static Error AccountNotFound(string key) => Error.Rule("ledger.account_not_found", $"Account '{key}' does not exist.");

    public static Error AccountInactive(string code) => Error.Rule("ledger.account_inactive", $"Account '{code}' is inactive.");
}
