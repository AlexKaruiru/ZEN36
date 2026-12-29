package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** Same codes and messages as LedgerErrors in .NET, in the same order (constants first). */
public final class LedgerErrors {

    private LedgerErrors() { }

    public static final Error ACCOUNT_CODE_REQUIRED = Error.validation("ledger.account_code_required",
        "Account code is required.");

    public static final Error ACCOUNT_NAME_REQUIRED = Error.validation("ledger.account_name_required",
        "Account name is required.");

    public static final Error JOURNAL_TOO_FEW_LINES = Error.rule("ledger.journal_too_few_lines",
        "A journal needs at least two lines.");

    public static final Error JOURNAL_ZERO_TOTAL = Error.rule("ledger.journal_zero_total",
        "A journal must move a non-zero amount.");

    public static final Error JOURNAL_NOT_FOUND = Error.notFound("ledger.journal_not_found",
        "Journal not found.");

    public static final Error JOURNAL_ALREADY_REVERSED = Error.conflict("ledger.journal_already_reversed",
        "This journal has already been reversed.");

    public static final Error PERIOD_CODE_REQUIRED = Error.validation("ledger.period_code_required",
        "Period code is required.");

    public static final Error PERIOD_DATES_INVALID = Error.validation("ledger.period_dates_invalid",
        "The end date may not be before the start date.");

    public static final Error PERIOD_NOT_FOUND = Error.notFound("ledger.period_not_found",
        "Fiscal period not found.");

    public static final Error PERIOD_SAVED_CONCURRENTLY = Error.conflict("ledger.period_conflict",
        "Another user just saved a period with the same code or overlapping dates. Reload and try again.");

    public static final Error RULE_CODE_INVALID = Error.validation("ledger.rule_code_invalid",
        "Rule code must be lower-case words separated by dots, e.g. sales.invoice (max 50).");

    public static final Error RULE_DESCRIPTION_REQUIRED = Error.validation("ledger.rule_description_required",
        "Rule description is required.");

    public static final Error RULE_NEEDS_BOTH_SIDES = Error.validation("ledger.rule_needs_both_sides",
        "A posting rule needs at least one debit line and one credit line.");

    public static final Error TAX_CODE_INVALID = Error.validation("ledger.tax_code_invalid",
        "Tax code is required (max 20 characters).");

    public static final Error TAX_NAME_REQUIRED = Error.validation("ledger.tax_name_required",
        "Tax code name is required.");

    public static final Error TAX_RATE_INVALID = Error.validation("ledger.tax_rate_invalid",
        "Tax rate must be a percent from 0 to 100 with at most 4 decimals.");

    public static final Error TAX_ACCOUNTS_REQUIRED = Error.validation("ledger.tax_accounts_required",
        "A tax code with a rate above 0 needs an output and an input account.");

    public static final Error TAX_AMOUNT_INVALID = Error.validation("ledger.tax_amount_invalid",
        "Amount must be 0 or more with at most 2 decimals.");

    public static final Error CURRENCY_CODE_INVALID = Error.validation("ledger.currency_code_invalid",
        "Currency code must be 3 letters (ISO 4217), e.g. KES.");

    public static final Error CURRENCY_NAME_REQUIRED = Error.validation("ledger.currency_name_required",
        "Currency name is required.");

    public static final Error CURRENCY_DECIMALS_INVALID = Error.validation("ledger.currency_decimals_invalid",
        "Decimal places must be 0 to 4.");

    public static final Error RATE_INVALID = Error.validation("ledger.rate_invalid",
        "Rate must be above 0 with at most 8 decimals.");

    public static final Error BASE_CURRENCY_MISSING = Error.rule("ledger.base_currency_missing",
        "No base currency is set up yet. Create one with isBase = true first.");

    public static final Error BASE_CURRENCY_EXISTS = Error.conflict("ledger.base_currency_exists",
        "A base currency already exists; it never changes.");

    public static final Error CUSTOMER_CODE_INVALID = Error.validation("ledger.customer_code_invalid",
        "Customer code is required (max 20 characters).");

    public static final Error CUSTOMER_NAME_REQUIRED = Error.validation("ledger.customer_name_required",
        "Customer name is required.");

    public static final Error CUSTOMER_SETUP_INVALID = Error.validation("ledger.customer_setup_invalid",
        "Customer needs a currency and a receivable account; terms 0 to 365 days; credit limit 0 or more.");

    public static final Error INVOICE_DESCRIPTION_REQUIRED = Error.validation("ledger.invoice_description_required",
        "Invoice description is required.");

    public static final Error INVOICE_NEEDS_LINES = Error.validation("ledger.invoice_needs_lines",
        "An invoice needs at least one line.");

    public static final Error INVOICE_ZERO = Error.validation("ledger.invoice_zero",
        "Invoice total must be above 0.");

    public static final Error RECEIPT_BANK_REQUIRED = Error.validation("ledger.receipt_bank_required",
        "Bank or cash account is required.");

    public static final Error ALLOCATIONS_INVALID = Error.validation("ledger.allocations_invalid",
        "Each allocation needs a positive amount in the currency's decimals, one per invoice.");

    public static final Error ALLOCATIONS_EXCEED_RECEIPT = Error.validation("ledger.allocations_exceed_receipt",
        "Allocations add up to more than the receipt or payment.");

    public static final Error FX_ACCOUNT_MISSING = Error.rule("ledger.fx_account_missing",
        "This receipt has a realised exchange difference; set Ledger:RealizedFxAccountCode in the configuration.");

    public static final Error SUPPLIER_CODE_INVALID = Error.validation("ledger.supplier_code_invalid",
        "Supplier code is required (max 20 characters).");

    public static final Error SUPPLIER_NAME_REQUIRED = Error.validation("ledger.supplier_name_required",
        "Supplier name is required.");

    public static final Error SUPPLIER_SETUP_INVALID = Error.validation("ledger.supplier_setup_invalid",
        "Supplier needs a currency and a payable account; terms 0 to 365 days; credit limit 0 or more.");

    public static final Error BILL_DESCRIPTION_REQUIRED = Error.validation("ledger.bill_description_required",
        "Bill description is required.");

    public static final Error BILL_NEEDS_LINES = Error.validation("ledger.bill_needs_lines",
        "An bill needs at least one line.");

    public static final Error BILL_ZERO = Error.validation("ledger.bill_zero",
        "Bill total must be above 0.");

    public static final Error PAYMENT_BANK_REQUIRED = Error.validation("ledger.payment_bank_required",
        "Bank or cash account is required.");

    public static final Error SUPPLIER_INVOICE_NUMBER_REQUIRED = Error.validation("ledger.supplier_invoice_number_required",
        "The supplier's invoice number is required (max 50).");

    public static final Error BANK_CODE_INVALID = Error.validation("ledger.bank_code_invalid",
        "Bank account code is required (max 20 characters).");

    public static final Error BANK_SETUP_INVALID = Error.validation("ledger.bank_setup_invalid",
        "Bank account needs a currency and a GL account.");

    public static final Error BANK_NAME_REQUIRED = Error.validation("ledger.bank_name_required",
        "Bank account name is required.");

    public static final Error BANK_LAST4_INVALID = Error.validation("ledger.bank_last4_invalid",
        "Account number: give only the last 4 digits.");

    public static final Error BANK_ENTRY_DESCRIPTION_REQUIRED = Error.validation("ledger.bank_entry_description_required",
        "Description is required.");

    public static final Error BANK_ENTRY_COUNTER_REQUIRED = Error.validation("ledger.bank_entry_counter_required",
        "A receipt or payment needs the other side's GL account.");

    public static final Error TRANSFER_NEEDS_TARGET_BANK = Error.validation("ledger.transfer_needs_target",
        "A transfer needs the bank account it goes to.");

    public static final Error TRANSFER_SAME_BANK = Error.validation("ledger.transfer_same_bank",
        "The other side cannot be this bank account itself.");

    public static final Error TRANSFER_CURRENCY_MISMATCH = Error.rule("ledger.transfer_currency_mismatch",
        "Both bank accounts must be in the same currency.");

    public static final Error STATEMENT_AMOUNT_INVALID = Error.validation("ledger.statement_amount_invalid",
        "Statement amount must not be 0 (in positive, out negative) and fit the currency's decimals.");

    public static final Error STATEMENT_DESCRIPTION_REQUIRED = Error.validation("ledger.statement_description_required",
        "Statement line description is required.");

    public static final Error STATEMENT_LINE_ALREADY_MATCHED = Error.conflict("ledger.statement_line_matched",
        "This statement line is already matched; unmatch it first.");

    public static final Error STATEMENT_LINE_NOT_MATCHED = Error.conflict("ledger.statement_line_not_matched",
        "This statement line is not matched.");

    public static final Error JOURNAL_LINE_ALREADY_MATCHED = Error.conflict("ledger.journal_line_matched",
        "That journal line is already matched to another statement line.");

    public static final Error BUDGET_CODE_INVALID = Error.validation("ledger.budget_code_invalid",
        "Budget code: letters, digits, '.', '_' or '-', max 20.");

    public static final Error BUDGET_PERIOD_INVALID = Error.validation("ledger.budget_period_invalid",
        "A budget starts on the 1st of a month and runs 1 to 24 months.");

    public static final Error BUDGET_NAME_REQUIRED = Error.validation("ledger.budget_name_required",
        "Budget name is required.");

    public static final Error BUDGET_NEEDS_LINES = Error.validation("ledger.budget_needs_lines",
        "A budget needs at least one account line.");

    public static final Error BUDGET_RANGE_INVALID = Error.validation("ledger.budget_range_invalid",
        "'from' must be on or before 'to'.");

    public static final Error REPORT_RANGE_INVALID = Error.validation("ledger.report_range_invalid",
        "'from' must be on or before 'to'.");

    public static final Error YEAR_END_NOTHING_TO_CLOSE = Error.conflict("ledger.year_end_nothing_to_close",
        "Income and expense accounts are already zero up to this date; nothing to close.");

    public static final Error RETAINED_EARNINGS_NOT_SET = Error.rule("ledger.retained_earnings_not_set",
        "Set Ledger:RetainedEarningsAccountCode (an active Equity account) before closing a year.");

    public static final Error IDEMPOTENCY_KEY_TOO_LONG = Error.validation("ledger.idempotency_key_too_long",
        "Idempotency key: max 100 characters.");

    public static final Error IDEMPOTENCY_KEY_USED = Error.conflict("ledger.idempotency_key_used",
        "A journal with this idempotency key was just posted.");

    public static Error ruleLineInvalid(int lineNo) {
        return Error.validation("ledger.rule_line_invalid", "Rule line " + lineNo + ": account code is required and the amount key must be lower-case letters, digits or _ (max 30).");
    }

    public static Error ruleNotFound(String code) {
        return Error.notFound("ledger.rule_not_found", "Posting rule '" + code + "' not found.");
    }

    public static Error ruleCodeTaken(String code) {
        return Error.conflict("ledger.rule_code_taken", "Posting rule '" + code + "' already exists.");
    }

    public static Error ruleNotApproved(String code, ApprovalStatus status) {
        return Error.rule("ledger.rule_not_approved", "Posting rule '" + code + "' is " + status + "; only approved rules can post.");
    }

    public static Error ruleAmountUnknown(String code, String key) {
        return Error.rule("ledger.rule_amount_unknown", "Posting rule '" + code + "' has no amount '" + key + "'.");
    }

    public static Error ruleAmountMissing(String code, String key) {
        return Error.rule("ledger.rule_amount_missing", "Posting rule '" + code + "' needs amount '" + key + "'.");
    }

    public static Error ruleAmountNegative(String key) {
        return Error.rule("ledger.rule_amount_negative", "Amount '" + key + "' may not be negative.");
    }

    public static Error periodCodeTaken(String code) {
        return Error.conflict("ledger.period_code_taken", "Period code '" + code + "' already exists.");
    }

    public static Error periodOverlaps(String other) {
        return Error.conflict("ledger.period_overlaps", "The dates overlap period '" + other + "'.");
    }

    public static Error periodAlreadyClosed(String code) {
        return Error.conflict("ledger.period_already_closed", "Period '" + code + "' is already closed.");
    }

    public static Error periodAlreadyOpen(String code) {
        return Error.conflict("ledger.period_already_open", "Period '" + code + "' is already open.");
    }

    public static Error periodClosed(String code, LocalDate date) {
        return Error.rule("ledger.period_closed", date + " falls in closed period '" + code + "'. Reopen it or use a date in an open period.");
    }

    public static Error accountCodeTaken(String code) {
        return Error.conflict("ledger.account_code_taken", "Account code '" + code + "' already exists.");
    }

    public static Error lineAmountInvalid(int lineNo) {
        return Error.rule("ledger.line_amount_invalid", "Line " + lineNo + ": exactly one of debit or credit must be above zero, with at most 4 decimals.");
    }

    public static Error journalUnbalanced(BigDecimal debit, BigDecimal credit) {
        return Error.rule("ledger.journal_unbalanced", "Total debits (" + n(debit) + ") must equal total credits (" + n(credit) + ").");
    }

    public static Error accountNotFound(String key) {
        return Error.rule("ledger.account_not_found", "Account '" + key + "' does not exist.");
    }

    public static Error accountInactive(String code) {
        return Error.rule("ledger.account_inactive", "Account '" + code + "' is inactive.");
    }

    public static Error taxCodeNotFound(String code) {
        return Error.notFound("ledger.tax_code_not_found", "Tax code '" + code + "' not found.");
    }

    public static Error taxCodeTaken(String code) {
        return Error.conflict("ledger.tax_code_taken", "Tax code '" + code + "' already exists.");
    }

    public static Error taxCodeAlreadyInState(String code, boolean active) {
        return Error.conflict(active ? "ledger.tax_code_already_active" : "ledger.tax_code_already_inactive", "Tax code '" + code + "' is already " + (active ? "active" : "inactive") + ".");
    }

    public static Error taxCodeNotApproved(String code, ApprovalStatus status) {
        return Error.rule("ledger.tax_code_not_approved", "Tax code '" + code + "' is " + status + "; only approved codes can be used.");
    }

    public static Error taxCodeInactive(String code) {
        return Error.rule("ledger.tax_code_inactive", "Tax code '" + code + "' is inactive.");
    }

    public static Error taxAccountWrongType(String code, String role) {
        return Error.rule("ledger.tax_account_wrong_type", "Account '" + code + "' cannot be the tax " + role + " account (output: Liability; input: Asset or Liability).");
    }

    public static Error currencyNotFound(String code) {
        return Error.notFound("ledger.currency_not_found", "Currency '" + code + "' not found.");
    }

    public static Error currencyCodeTaken(String code) {
        return Error.conflict("ledger.currency_code_taken", "Currency '" + code + "' already exists.");
    }

    public static Error currencyAlreadyInState(String code, boolean active) {
        return Error.conflict(active ? "ledger.currency_already_active" : "ledger.currency_already_inactive", "Currency '" + code + "' is already " + (active ? "active" : "inactive") + ".");
    }

    public static Error baseCurrencyCannotDeactivate(String code) {
        return Error.rule("ledger.base_currency_locked", "Base currency '" + code + "' cannot be deactivated.");
    }

    public static Error currencyInactive(String code) {
        return Error.rule("ledger.currency_inactive", "Currency '" + code + "' is inactive.");
    }

    public static Error currencyAmountInvalid(String code, int decimals) {
        return Error.validation("ledger.currency_amount_invalid", "Amount in " + code + " must be 0 or more with at most " + decimals + " decimals.");
    }

    public static Error rateForBaseCurrency(String code) {
        return Error.rule("ledger.rate_for_base", "'" + code + "' is the base currency; its rate is always 1.");
    }

    public static Error rateNotFound(UUID id) {
        return Error.notFound("ledger.rate_not_found", "Exchange rate '" + id + "' not found.");
    }

    public static Error rateExists(String code, LocalDate date) {
        return Error.conflict("ledger.rate_exists", code + " already has a rate on " + date + "; correct that one instead.");
    }

    public static Error rateNotApproved(String code, LocalDate date) {
        return Error.rule("ledger.rate_not_approved", "The " + code + " rate of " + date + " is not approved.");
    }

    public static Error noRateOnOrBefore(String code, LocalDate date) {
        return Error.rule("ledger.rate_missing", "No approved " + code + " rate on or before " + date + ".");
    }

    public static Error customerNotFound(String code) {
        return Error.notFound("ledger.customer_not_found", "Customer '" + code + "' not found.");
    }

    public static Error customerCodeTaken(String code) {
        return Error.conflict("ledger.customer_code_taken", "Customer '" + code + "' already exists.");
    }

    public static Error customerAlreadyInState(String code, boolean active) {
        return Error.conflict(active ? "ledger.customer_already_active" : "ledger.customer_already_inactive", "Customer '" + code + "' is already " + (active ? "active" : "inactive") + ".");
    }

    public static Error customerInactive(String code) {
        return Error.rule("ledger.customer_inactive", "Customer '" + code + "' is inactive.");
    }

    public static Error accountWrongType(String code, String expected) {
        return Error.rule("ledger.account_wrong_type", "Account '" + code + "' must be of type " + expected + ".");
    }

    public static Error creditLimitExceeded(String code, BigDecimal limit, BigDecimal wouldOwe) {
        return Error.rule("ledger.credit_limit_exceeded", "Customer '" + code + "' would owe " + n(wouldOwe) + ", above its credit limit of " + n(limit) + ".");
    }

    public static Error invoiceLineInvalid(int lineNo) {
        return Error.validation("ledger.invoice_line_invalid", "Invoice line " + lineNo + ": description and income account are required, quantity above 0, price 0 or more.");
    }

    public static Error invoiceNotFound(UUID id) {
        return Error.notFound("ledger.invoice_not_found", "Invoice '" + id + "' not found.");
    }

    public static Error invoiceNotPostable(String number) {
        return Error.conflict("ledger.invoice_not_postable", "Invoice " + number + " is not approved or is already posted.");
    }

    public static Error invoiceNotPosted(String number) {
        return Error.rule("ledger.invoice_not_posted", "Invoice " + number + " is not posted yet.");
    }

    public static Error allocationTooLarge(String number, BigDecimal outstanding) {
        return Error.rule("ledger.allocation_too_large", "Document " + number + " has " + n(outstanding) + " outstanding; allocate that or less.");
    }

    public static Error allocationWrongCustomer(UUID invoiceId) {
        return Error.rule("ledger.allocation_wrong_customer", "Invoice '" + invoiceId + "' is not this customer's.");
    }

    public static Error receiptNotFound(UUID id) {
        return Error.notFound("ledger.receipt_not_found", "Receipt '" + id + "' not found.");
    }

    public static Error receiptNotPostable(String number) {
        return Error.conflict("ledger.receipt_not_postable", "Receipt " + number + " is not approved or is already posted.");
    }

    public static Error supplierNotFound(String code) {
        return Error.notFound("ledger.supplier_not_found", "Supplier '" + code + "' not found.");
    }

    public static Error supplierCodeTaken(String code) {
        return Error.conflict("ledger.supplier_code_taken", "Supplier '" + code + "' already exists.");
    }

    public static Error supplierAlreadyInState(String code, boolean active) {
        return Error.conflict(active ? "ledger.supplier_already_active" : "ledger.supplier_already_inactive", "Supplier '" + code + "' is already " + (active ? "active" : "inactive") + ".");
    }

    public static Error supplierInactive(String code) {
        return Error.rule("ledger.supplier_inactive", "Supplier '" + code + "' is inactive.");
    }

    public static Error billLineInvalid(int lineNo) {
        return Error.validation("ledger.bill_line_invalid", "Bill line " + lineNo + ": description and expense account are required, quantity above 0, price 0 or more.");
    }

    public static Error billNotFound(UUID id) {
        return Error.notFound("ledger.bill_not_found", "Bill '" + id + "' not found.");
    }

    public static Error billNotPostable(String number) {
        return Error.conflict("ledger.bill_not_postable", "Bill " + number + " is not approved or is already posted.");
    }

    public static Error billNotPosted(String number) {
        return Error.rule("ledger.bill_not_posted", "Bill " + number + " is not posted yet.");
    }

    public static Error allocationWrongSupplier(UUID billId) {
        return Error.rule("ledger.allocation_wrong_supplier", "Bill '" + billId + "' is not this supplier's.");
    }

    public static Error paymentNotFound(UUID id) {
        return Error.notFound("ledger.payment_not_found", "Payment '" + id + "' not found.");
    }

    public static Error paymentNotPostable(String number) {
        return Error.conflict("ledger.payment_not_postable", "Payment " + number + " is not approved or is already posted.");
    }

    public static Error billDuplicate(String supplier, String supplierInvoiceNumber) {
        return Error.conflict("ledger.bill_duplicate", "Supplier '" + supplier + "' invoice '" + supplierInvoiceNumber + "' is already booked.");
    }

    public static Error bankNotFound(String code) {
        return Error.notFound("ledger.bank_not_found", "Bank account '" + code + "' not found.");
    }

    public static Error bankCodeTaken(String code) {
        return Error.conflict("ledger.bank_code_taken", "Bank account '" + code + "' already exists.");
    }

    public static Error bankGlTaken(String gl) {
        return Error.conflict("ledger.bank_gl_taken", "GL account '" + gl + "' already belongs to another bank account.");
    }

    public static Error bankNotBaseCurrency(String code) {
        return Error.rule("ledger.bank_not_base", "Bank accounts must be in the base currency (" + code + ") for now; foreign bank accounts come later.");
    }

    public static Error bankAlreadyInState(String code, boolean active) {
        return Error.conflict(active ? "ledger.bank_already_active" : "ledger.bank_already_inactive", "Bank account '" + code + "' is already " + (active ? "active" : "inactive") + ".");
    }

    public static Error bankInactive(String code) {
        return Error.rule("ledger.bank_inactive", "Bank account '" + code + "' is inactive.");
    }

    public static Error bankEntryNotFound(UUID id) {
        return Error.notFound("ledger.bank_entry_not_found", "Bank entry '" + id + "' not found.");
    }

    public static Error bankEntryNotPostable(String number) {
        return Error.conflict("ledger.bank_entry_not_postable", "Bank entry " + number + " is not approved or is already posted.");
    }

    public static Error statementLineNotFound(UUID id) {
        return Error.notFound("ledger.statement_line_not_found", "Statement line '" + id + "' not found.");
    }

    public static Error journalLineNotOnBank(UUID id, String gl) {
        return Error.rule("ledger.journal_line_not_on_bank", "Journal line '" + id + "' is not on GL account " + gl + ".");
    }

    public static Error matchAmountDiffers(BigDecimal statement, BigDecimal book) {
        return Error.rule("ledger.match_amount_differs", "Statement amount " + n(statement) + " differs from the journal line's " + n(book) + ".");
    }

    public static Error budgetLineInvalid(String account) {
        return Error.validation("ledger.budget_line_invalid", "Budget line '" + account + "': account code is required and may appear once.");
    }

    public static Error budgetAmountsInvalid(String account, int months) {
        return Error.validation("ledger.budget_amounts_invalid", "Budget line '" + account + "': give " + months + " monthly amounts (0 or more, max 4 decimals) or one total.");
    }

    public static Error budgetNotFound(String code) {
        return Error.notFound("ledger.budget_not_found", "Budget '" + code + "' not found.");
    }

    public static Error budgetCodeTaken(String code) {
        return Error.conflict("ledger.budget_code_taken", "Budget '" + code + "' already exists.");
    }

    public static Error budgetNotApproved(String code) {
        return Error.rule("ledger.budget_not_approved", "Budget '" + code + "' is not approved.");
    }

    public static Error yearEndNoPeriod(LocalDate date) {
        return Error.rule("ledger.year_end_no_period", "No open fiscal period covers " + date + ".");
    }

    public static Error fromOtherModule(String number) {
        return Error.rule("ledger.from_other_module", number + " was made by another module, from a record there, so it cannot be corrected here.");
    }

    // ---- Credit and debit notes, refunds, leftover credit

    public static final Error NOTE_DESCRIPTION_REQUIRED = Error.validation("ledger.note_description_required", "Say why: the description is required.");
    public static final Error NOTE_NEEDS_LINES = Error.validation("ledger.note_needs_lines", "A note needs at least one line.");
    public static final Error NOTE_ZERO = Error.validation("ledger.note_zero", "The note's total must be above 0.");

    public static Error noteLineInvalid(int lineNo) {
        return Error.validation("ledger.note_line_invalid", "Line " + lineNo + ": description and account are required, quantity above 0, price 0 or more.");
    }

    public static Error noteTooLarge(String document, BigDecimal left) {
        return Error.rule("ledger.note_too_large", "Only " + money(left) + " of " + document + " can still be credited.");
    }

    public static Error creditTooSmall(String number, BigDecimal available) {
        return Error.rule("ledger.credit_too_small", number + " has " + money(available) + " left to use.");
    }

    public static Error documentOfAnotherParty(String number) {
        return Error.rule("ledger.document_of_another_party", number + " belongs to another customer or supplier.");
    }

    public static Error documentNotPosted(String number) { return Error.rule("ledger.document_not_posted", number + " is not posted yet."); }

    public static Error dateBefore(String number, LocalDate date) {
        return Error.rule("ledger.date_before", "The date cannot be before that of " + number + ", " + date + ".");
    }

    public static Error notPostable(String number) { return Error.conflict("ledger.not_postable", number + " is not approved or is already posted."); }

    public static Error noteNotFound(UUID id) { return Error.notFound("ledger.note_not_found", "Note '" + id + "' not found."); }

    public static Error refundNotFound(UUID id) { return Error.notFound("ledger.refund_not_found", "Refund '" + id + "' not found."); }

    public static Error creditNotFound(UUID id) { return Error.notFound("ledger.credit_not_found", "There is no credit '" + id + "'."); }

    /** At least two decimals, at most four. */
    private static String money(BigDecimal value) {
        var plain = value.stripTrailingZeros();
        return plain.setScale(Math.max(2, plain.scale())).toPlainString();
    }

    private static String n(BigDecimal value) { return value.stripTrailingZeros().toPlainString(); }
}
