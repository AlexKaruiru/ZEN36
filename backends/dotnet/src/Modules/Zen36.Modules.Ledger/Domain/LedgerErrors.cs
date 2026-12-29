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

    public static readonly Error TaxCodeInvalid = Error.Validation("ledger.tax_code_invalid", "Tax code is required (max 20 characters).");

    public static readonly Error TaxNameRequired = Error.Validation("ledger.tax_name_required", "Tax code name is required.");

    public static readonly Error TaxRateInvalid = Error.Validation("ledger.tax_rate_invalid", "Tax rate must be a percent from 0 to 100 with at most 4 decimals.");

    public static readonly Error TaxAccountsRequired = Error.Validation("ledger.tax_accounts_required", "A tax code with a rate above 0 needs an output and an input account.");

    public static readonly Error TaxAmountInvalid = Error.Validation("ledger.tax_amount_invalid", "Amount must be 0 or more with at most 2 decimals.");

    public static Error TaxCodeNotFound(string code) => Error.NotFound("ledger.tax_code_not_found", $"Tax code '{code}' not found.");

    public static Error TaxCodeTaken(string code) => Error.Conflict("ledger.tax_code_taken", $"Tax code '{code}' already exists.");

    public static Error TaxCodeAlreadyInState(string code, bool active) =>
        Error.Conflict(active ? "ledger.tax_code_already_active" : "ledger.tax_code_already_inactive", $"Tax code '{code}' is already {(active ? "active" : "inactive")}.");

    public static Error TaxCodeNotApproved(string code, SharedKernel.Auditing.ApprovalStatus status) =>
        Error.Rule("ledger.tax_code_not_approved", $"Tax code '{code}' is {status}; only approved codes can be used.");

    public static Error TaxCodeInactive(string code) => Error.Rule("ledger.tax_code_inactive", $"Tax code '{code}' is inactive.");

    public static Error TaxAccountWrongType(string code, string role) =>
        Error.Rule("ledger.tax_account_wrong_type", $"Account '{code}' cannot be the tax {role} account (output: Liability; input: Asset or Liability).");

    public static readonly Error CurrencyCodeInvalid = Error.Validation("ledger.currency_code_invalid", "Currency code must be 3 letters (ISO 4217), e.g. KES.");

    public static readonly Error CurrencyNameRequired = Error.Validation("ledger.currency_name_required", "Currency name is required.");

    public static readonly Error CurrencyDecimalsInvalid = Error.Validation("ledger.currency_decimals_invalid", "Decimal places must be 0 to 4.");

    public static readonly Error RateInvalid = Error.Validation("ledger.rate_invalid", "Rate must be above 0 with at most 8 decimals.");

    public static readonly Error BaseCurrencyMissing = Error.Rule("ledger.base_currency_missing", "No base currency is set up yet. Create one with isBase = true first.");

    public static readonly Error BaseCurrencyExists = Error.Conflict("ledger.base_currency_exists", "A base currency already exists; it never changes.");

    public static Error CurrencyNotFound(string code) => Error.NotFound("ledger.currency_not_found", $"Currency '{code}' not found.");

    public static Error CurrencyCodeTaken(string code) => Error.Conflict("ledger.currency_code_taken", $"Currency '{code}' already exists.");

    public static Error CurrencyAlreadyInState(string code, bool active) =>
        Error.Conflict(active ? "ledger.currency_already_active" : "ledger.currency_already_inactive", $"Currency '{code}' is already {(active ? "active" : "inactive")}.");

    public static Error BaseCurrencyCannotDeactivate(string code) => Error.Rule("ledger.base_currency_locked", $"Base currency '{code}' cannot be deactivated.");

    public static Error CurrencyInactive(string code) => Error.Rule("ledger.currency_inactive", $"Currency '{code}' is inactive.");

    public static Error CurrencyAmountInvalid(string code, int decimals) =>
        Error.Validation("ledger.currency_amount_invalid", $"Amount in {code} must be 0 or more with at most {decimals} decimals.");

    public static Error RateForBaseCurrency(string code) => Error.Rule("ledger.rate_for_base", $"'{code}' is the base currency; its rate is always 1.");

    public static Error RateNotFound(Guid id) => Error.NotFound("ledger.rate_not_found", $"Exchange rate '{id}' not found.");

    public static Error RateExists(string code, DateOnly date) => Error.Conflict("ledger.rate_exists", $"{code} already has a rate on {date:yyyy-MM-dd}; correct that one instead.");

    public static Error RateNotApproved(string code, DateOnly date) => Error.Rule("ledger.rate_not_approved", $"The {code} rate of {date:yyyy-MM-dd} is not approved.");

    public static Error NoRateOnOrBefore(string code, DateOnly date) =>
        Error.Rule("ledger.rate_missing", $"No approved {code} rate on or before {date:yyyy-MM-dd}.");

    public static readonly Error CustomerCodeInvalid = Error.Validation("ledger.customer_code_invalid", "Customer code is required (max 20 characters).");

    public static readonly Error CustomerNameRequired = Error.Validation("ledger.customer_name_required", "Customer name is required.");

    public static readonly Error CustomerSetupInvalid = Error.Validation("ledger.customer_setup_invalid", "Customer needs a currency and a receivable account; terms 0 to 365 days; credit limit 0 or more.");

    public static readonly Error InvoiceDescriptionRequired = Error.Validation("ledger.invoice_description_required", "Invoice description is required.");

    public static readonly Error InvoiceNeedsLines = Error.Validation("ledger.invoice_needs_lines", "An invoice needs at least one line.");

    public static readonly Error InvoiceZero = Error.Validation("ledger.invoice_zero", "Invoice total must be above 0.");

    public static readonly Error ReceiptBankRequired = Error.Validation("ledger.receipt_bank_required", "Bank or cash account is required.");

    public static readonly Error AllocationsInvalid = Error.Validation("ledger.allocations_invalid", "Each allocation needs a positive amount in the currency's decimals, one per invoice.");

    public static readonly Error AllocationsExceedReceipt = Error.Validation("ledger.allocations_exceed_receipt", "Allocations add up to more than the receipt or payment.");

    public static readonly Error FxAccountMissing = Error.Rule("ledger.fx_account_missing", "This has a realised exchange difference; set Ledger:RealizedFxAccountCode in the configuration.");

    public static Error CustomerNotFound(string code) => Error.NotFound("ledger.customer_not_found", $"Customer '{code}' not found.");

    public static Error CustomerCodeTaken(string code) => Error.Conflict("ledger.customer_code_taken", $"Customer '{code}' already exists.");

    public static Error CustomerAlreadyInState(string code, bool active) =>
        Error.Conflict(active ? "ledger.customer_already_active" : "ledger.customer_already_inactive", $"Customer '{code}' is already {(active ? "active" : "inactive")}.");

    public static Error CustomerInactive(string code) => Error.Rule("ledger.customer_inactive", $"Customer '{code}' is inactive.");

    public static Error AccountWrongType(string code, string expected) => Error.Rule("ledger.account_wrong_type", $"Account '{code}' must be of type {expected}.");

    public static Error CreditLimitExceeded(string code, decimal limit, decimal wouldOwe) =>
        Error.Rule("ledger.credit_limit_exceeded", $"Customer '{code}' would owe {wouldOwe}, above its credit limit of {limit}.");

    public static Error InvoiceLineInvalid(int lineNo) =>
        Error.Validation("ledger.invoice_line_invalid", $"Invoice line {lineNo}: description and income account are required, quantity above 0, price 0 or more.");

    public static Error InvoiceNotFound(Guid id) => Error.NotFound("ledger.invoice_not_found", $"Invoice '{id}' not found.");

    public static Error InvoiceNotPostable(string number) => Error.Conflict("ledger.invoice_not_postable", $"Invoice {number} is not approved or is already posted.");

    public static Error InvoiceNotPosted(string number) => Error.Rule("ledger.invoice_not_posted", $"Invoice {number} is not posted yet.");

    public static Error AllocationTooLarge(string number, decimal outstanding) =>
        Error.Rule("ledger.allocation_too_large", $"Document {number} has {outstanding} outstanding; allocate that or less.");

    public static Error AllocationWrongCustomer(Guid invoiceId) => Error.Rule("ledger.allocation_wrong_customer", $"Invoice '{invoiceId}' is not this customer's.");

    public static Error ReceiptNotFound(Guid id) => Error.NotFound("ledger.receipt_not_found", $"Receipt '{id}' not found.");

    public static Error ReceiptNotPostable(string number) => Error.Conflict("ledger.receipt_not_postable", $"Receipt {number} is not approved or is already posted.");

    public static readonly Error SupplierCodeInvalid = Error.Validation("ledger.supplier_code_invalid", "Supplier code is required (max 20 characters).");

    public static readonly Error SupplierNameRequired = Error.Validation("ledger.supplier_name_required", "Supplier name is required.");

    public static readonly Error SupplierSetupInvalid = Error.Validation("ledger.supplier_setup_invalid", "Supplier needs a currency and a payable account; terms 0 to 365 days; credit limit 0 or more.");

    public static readonly Error BillDescriptionRequired = Error.Validation("ledger.bill_description_required", "Bill description is required.");

    public static readonly Error BillNeedsLines = Error.Validation("ledger.bill_needs_lines", "An bill needs at least one line.");

    public static readonly Error BillZero = Error.Validation("ledger.bill_zero", "Bill total must be above 0.");

    public static readonly Error PaymentBankRequired = Error.Validation("ledger.payment_bank_required", "Bank or cash account is required.");

    public static Error SupplierNotFound(string code) => Error.NotFound("ledger.supplier_not_found", $"Supplier '{code}' not found.");

    public static Error SupplierCodeTaken(string code) => Error.Conflict("ledger.supplier_code_taken", $"Supplier '{code}' already exists.");

    public static Error SupplierAlreadyInState(string code, bool active) =>
        Error.Conflict(active ? "ledger.supplier_already_active" : "ledger.supplier_already_inactive", $"Supplier '{code}' is already {(active ? "active" : "inactive")}.");

    public static Error SupplierInactive(string code) => Error.Rule("ledger.supplier_inactive", $"Supplier '{code}' is inactive.");

    public static Error BillLineInvalid(int lineNo) =>
        Error.Validation("ledger.bill_line_invalid", $"Bill line {lineNo}: description and expense account are required, quantity above 0, price 0 or more.");

    public static Error BillNotFound(Guid id) => Error.NotFound("ledger.bill_not_found", $"Bill '{id}' not found.");

    public static Error BillNotPostable(string number) => Error.Conflict("ledger.bill_not_postable", $"Bill {number} is not approved or is already posted.");

    public static Error BillNotPosted(string number) => Error.Rule("ledger.bill_not_posted", $"Bill {number} is not posted yet.");

    public static Error AllocationWrongSupplier(Guid billId) => Error.Rule("ledger.allocation_wrong_supplier", $"Bill '{billId}' is not this supplier's.");

    public static Error PaymentNotFound(Guid id) => Error.NotFound("ledger.payment_not_found", $"Payment '{id}' not found.");

    public static Error PaymentNotPostable(string number) => Error.Conflict("ledger.payment_not_postable", $"Payment {number} is not approved or is already posted.");

    public static readonly Error SupplierInvoiceNumberRequired =
        Error.Validation("ledger.supplier_invoice_number_required", "The supplier's invoice number is required (max 50).");

    public static Error FromOtherModule(string number) =>
        Error.Rule("ledger.from_other_module", $"{number} was made by another module, from a record there, so it cannot be corrected here.");

    public static Error BillDuplicate(string supplier, string supplierInvoiceNumber) =>
        Error.Conflict("ledger.bill_duplicate", $"Supplier '{supplier}' invoice '{supplierInvoiceNumber}' is already booked.");

    public static readonly Error NoteDescriptionRequired = Error.Validation("ledger.note_description_required", "Say why: the description is required.");

    public static readonly Error NoteNeedsLines = Error.Validation("ledger.note_needs_lines", "A note needs at least one line.");

    public static readonly Error NoteZero = Error.Validation("ledger.note_zero", "The note's total must be above 0.");

    public static Error NoteLineInvalid(int lineNo) =>
        Error.Validation("ledger.note_line_invalid", $"Line {lineNo}: description and account are required, quantity above 0, price 0 or more.");

    public static Error NoteTooLarge(string document, decimal left) =>
        Error.Rule("ledger.note_too_large", $"Only {left:0.00##} of {document} can still be credited.");

    public static Error CreditTooSmall(string number, decimal available) =>
        Error.Rule("ledger.credit_too_small", $"{number} has {available:0.00##} left to use.");

    public static Error DocumentOfAnotherParty(string number) => Error.Rule("ledger.document_of_another_party", $"{number} belongs to another customer or supplier.");

    public static Error DocumentNotPosted(string number) => Error.Rule("ledger.document_not_posted", $"{number} is not posted yet.");

    public static Error DateBefore(string number, DateOnly date) => Error.Rule("ledger.date_before", $"The date cannot be before that of {number}, {date:yyyy-MM-dd}.");

    public static Error NotPostable(string number) => Error.Conflict("ledger.not_postable", $"{number} is not approved or is already posted.");

    public static Error NoteNotFound(Guid id) => Error.NotFound("ledger.note_not_found", $"Note '{id}' not found.");

    public static Error RefundNotFound(Guid id) => Error.NotFound("ledger.refund_not_found", $"Refund '{id}' not found.");

    public static Error CreditNotFound(Guid id) => Error.NotFound("ledger.credit_not_found", $"There is no credit '{id}'.");

    public static readonly Error BankCodeInvalid = Error.Validation("ledger.bank_code_invalid", "Bank account code is required (max 20 characters).");

    public static readonly Error BankSetupInvalid = Error.Validation("ledger.bank_setup_invalid", "Bank account needs a currency and a GL account.");

    public static readonly Error BankNameRequired = Error.Validation("ledger.bank_name_required", "Bank account name is required.");

    public static readonly Error BankLast4Invalid = Error.Validation("ledger.bank_last4_invalid", "Account number: give only the last 4 digits.");

    public static readonly Error BankEntryDescriptionRequired = Error.Validation("ledger.bank_entry_description_required", "Description is required.");

    public static readonly Error BankEntryCounterRequired = Error.Validation("ledger.bank_entry_counter_required", "A receipt or payment needs the other side's GL account.");

    public static readonly Error TransferNeedsTargetBank = Error.Validation("ledger.transfer_needs_target", "A transfer needs the bank account it goes to.");

    public static readonly Error TransferSameBank = Error.Validation("ledger.transfer_same_bank", "The other side cannot be this bank account itself.");

    public static readonly Error TransferCurrencyMismatch = Error.Rule("ledger.transfer_currency_mismatch", "Both bank accounts must be in the same currency.");

    public static readonly Error StatementAmountInvalid = Error.Validation("ledger.statement_amount_invalid", "Statement amount must not be 0 (in positive, out negative) and fit the currency's decimals.");

    public static readonly Error StatementDescriptionRequired = Error.Validation("ledger.statement_description_required", "Statement line description is required.");

    public static readonly Error StatementLineAlreadyMatched = Error.Conflict("ledger.statement_line_matched", "This statement line is already matched; unmatch it first.");

    public static readonly Error StatementLineNotMatched = Error.Conflict("ledger.statement_line_not_matched", "This statement line is not matched.");

    public static readonly Error JournalLineAlreadyMatched = Error.Conflict("ledger.journal_line_matched", "That journal line is already matched to another statement line.");

    public static Error BankNotFound(string code) => Error.NotFound("ledger.bank_not_found", $"Bank account '{code}' not found.");

    public static Error BankCodeTaken(string code) => Error.Conflict("ledger.bank_code_taken", $"Bank account '{code}' already exists.");

    public static Error BankGlTaken(string gl) => Error.Conflict("ledger.bank_gl_taken", $"GL account '{gl}' already belongs to another bank account.");

    public static Error BankNotBaseCurrency(string code) =>
        Error.Rule("ledger.bank_not_base", $"Bank accounts must be in the base currency ({code}) for now; foreign bank accounts come later.");

    public static Error BankAlreadyInState(string code, bool active) =>
        Error.Conflict(active ? "ledger.bank_already_active" : "ledger.bank_already_inactive", $"Bank account '{code}' is already {(active ? "active" : "inactive")}.");

    public static Error BankInactive(string code) => Error.Rule("ledger.bank_inactive", $"Bank account '{code}' is inactive.");

    public static Error BankEntryNotFound(Guid id) => Error.NotFound("ledger.bank_entry_not_found", $"Bank entry '{id}' not found.");

    public static Error BankEntryNotPostable(string number) => Error.Conflict("ledger.bank_entry_not_postable", $"Bank entry {number} is not approved or is already posted.");

    public static Error StatementLineNotFound(Guid id) => Error.NotFound("ledger.statement_line_not_found", $"Statement line '{id}' not found.");

    public static Error JournalLineNotOnBank(Guid id, string gl) => Error.Rule("ledger.journal_line_not_on_bank", $"Journal line '{id}' is not on GL account {gl}.");

    public static Error MatchAmountDiffers(decimal statement, decimal book) =>
        Error.Rule("ledger.match_amount_differs", $"Statement amount {statement} differs from the journal line's {book}.");

    public static readonly Error BudgetCodeInvalid = Error.Validation("ledger.budget_code_invalid", "Budget code: letters, digits, '.', '_' or '-', max 20.");

    public static readonly Error BudgetPeriodInvalid = Error.Validation("ledger.budget_period_invalid", "A budget starts on the 1st of a month and runs 1 to 24 months.");

    public static readonly Error BudgetNameRequired = Error.Validation("ledger.budget_name_required", "Budget name is required.");

    public static readonly Error BudgetNeedsLines = Error.Validation("ledger.budget_needs_lines", "A budget needs at least one account line.");

    public static readonly Error BudgetRangeInvalid = Error.Validation("ledger.budget_range_invalid", "'from' must be on or before 'to'.");

    public static Error BudgetLineInvalid(string account) =>
        Error.Validation("ledger.budget_line_invalid", $"Budget line '{account}': account code is required and may appear once.");

    public static Error BudgetAmountsInvalid(string account, int months) =>
        Error.Validation("ledger.budget_amounts_invalid", $"Budget line '{account}': give {months} monthly amounts (0 or more, max 4 decimals) or one total.");

    public static Error BudgetNotFound(string code) => Error.NotFound("ledger.budget_not_found", $"Budget '{code}' not found.");

    public static Error BudgetCodeTaken(string code) => Error.Conflict("ledger.budget_code_taken", $"Budget '{code}' already exists.");

    public static Error BudgetNotApproved(string code) => Error.Rule("ledger.budget_not_approved", $"Budget '{code}' is not approved.");

    public static readonly Error ReportRangeInvalid = Error.Validation("ledger.report_range_invalid", "'from' must be on or before 'to'.");

    public static readonly Error YearEndNothingToClose = Error.Conflict("ledger.year_end_nothing_to_close", "Income and expense accounts are already zero up to this date; nothing to close.");

    public static readonly Error RetainedEarningsNotSet = Error.Rule("ledger.retained_earnings_not_set", "Set Ledger:RetainedEarningsAccountCode (an active Equity account) before closing a year.");

    public static Error YearEndNoPeriod(DateOnly date) => Error.Rule("ledger.year_end_no_period", $"No open fiscal period covers {date:yyyy-MM-dd}.");

    public static readonly Error IdempotencyKeyTooLong = Error.Validation("ledger.idempotency_key_too_long", "Idempotency key: max 100 characters.");

    public static readonly Error IdempotencyKeyUsed = Error.Conflict("ledger.idempotency_key_used", "A journal with this idempotency key was just posted.");
}
