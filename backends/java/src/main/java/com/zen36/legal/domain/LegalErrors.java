package com.zen36.legal.domain;

import com.zen36.sharedkernel.Error;
import java.util.UUID;

/** Same codes and messages as LegalErrors in .NET. */
public final class LegalErrors {

    private LegalErrors() { }

    public static final Error TEXT_INVALID = Error.validation("legal.text_invalid", "Titles and names 1 to 200 characters; type/category max 50; references max 100; notes max 1000.");

    public static final Error DATES_INVALID = Error.validation("legal.dates_invalid", "End dates cannot be before start dates.");

    public static final Error CONTRACT_TERMS_INVALID = Error.validation("legal.contract_terms_invalid",
        "Value 0 or more with a 3-letter currency; notice days 0..3650; auto-renewal needs an end date and a term of 1..120 months.");

    public static final Error AMOUNT_INVALID = Error.validation("legal.amount_invalid", "Amounts are above 0 with at most 2 decimals.");

    public static final Error FEE_TARGET_REQUIRED = Error.validation("legal.fee_target_required", "A legal fee is for one case or one contract.");

    public static final Error FEES_ACCOUNT_NOT_SET = Error.rule("legal.fees_account_not_set", "Set Legal:FeesExpenseAccountCode (an Expense account), or give one on the fee.");

    public static Error contractNotFound(UUID id) { return Error.notFound("legal.contract_not_found", "Contract " + id + " was not found."); }

    static Error contractNotActive(String number) { return Error.rule("legal.contract_not_active", "Contract " + number + " is not approved and in force."); }

    static Error contractDecided(String number) { return Error.rule("legal.contract_decided", "Contract " + number + " no longer waits for approval, so its terms cannot be changed."); }

    static Error renewalInvalid(String number) { return Error.rule("legal.renewal_invalid", "Contract " + number + ": the new end date must be after the current one."); }

    public static Error caseNotFound(UUID id) { return Error.notFound("legal.case_not_found", "Case " + id + " was not found."); }

    static Error caseClosed(String number) { return Error.rule("legal.case_closed", "Case " + number + " is closed."); }

    public static Error obligationNotFound(UUID id) { return Error.notFound("legal.obligation_not_found", "Obligation " + id + " was not found."); }

    static Error obligationDone(String number) { return Error.rule("legal.obligation_done", "Obligation " + number + " was one-off and is already complete."); }

    public static Error feeDuplicate(String supplier, String invoice) {
        return Error.conflict("legal.fee_duplicate", "Supplier " + supplier + " invoice " + invoice + " is already booked.");
    }

    public static Error supplierNotFound(String code) { return Error.notFound("legal.supplier_not_found", "Supplier " + code + " was not found or is inactive."); }

    public static Error accountInvalid(String code) { return Error.rule("legal.account_invalid", "GL account " + code + " must exist, be active and be an Expense account."); }
}
