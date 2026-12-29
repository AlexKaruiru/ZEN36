package com.zen36.fixedassets.domain;

import com.zen36.sharedkernel.Error;
import java.time.LocalDate;
import java.util.UUID;

/** Same codes and messages as FaErrors in .NET. */
public final class FaErrors {

    private FaErrors() { }

    public static final Error CATEGORY_CODE_INVALID = Error.validation("fa.category_code_invalid", "Category code: letters, digits, '.', '_' or '-', max 20.");

    public static final Error NAME_REQUIRED = Error.validation("fa.name_required", "Name is required (max 200).");

    public static final Error METHOD_TERMS_INVALID = Error.validation("fa.method_terms_invalid", "Straight line needs a useful life of 1-1200 months; reducing balance needs an annual rate above 0 and up to 100%.");

    public static final Error ACCOUNTS_REQUIRED = Error.validation("fa.accounts_required", "All four GL accounts are required.");

    public static final Error ASSET_AMOUNTS_INVALID = Error.validation("fa.asset_amounts_invalid", "Cost must be above 0, residual value 0 or more and below cost, opening depreciation 0 up to cost less residual, all within the currency's decimals.");

    public static final Error ASSET_DATES_INVALID = Error.validation("fa.asset_dates_invalid", "Depreciation starts on the 1st of a month, not before the acquisition month. Opening depreciation needs 'depreciatedToMonth' (1st of a month, not before the start), and only then.");

    public static final Error FUNDING_ACCOUNT_REQUIRED = Error.validation("fa.funding_account_required", "Give the GL account the cost is credited to (bank, payables or clearing).");

    public static final Error PROCEEDS_ACCOUNT_REQUIRED = Error.validation("fa.proceeds_account_required", "Proceeds above 0 need the GL account they are received into.");

    public static final Error PROCEEDS_INVALID = Error.validation("fa.proceeds_invalid", "Proceeds must be 0 or more, within the currency's decimals.");

    public static final Error MONTH_INVALID = Error.validation("fa.month_invalid", "Give the 1st of a month.");

    public static final Error RUN_PENDING = Error.conflict("fa.run_pending", "A depreciation run or disposal is waiting for approval or posting; finish it first.");

    public static final Error ADJUSTMENT_FIELDS_REQUIRED = Error.validation("fa.adjustment_fields_required", "Give the contra GL account (max 20) and a reason (max 200).");

    public static Error categoryNotFound(String code) { return Error.notFound("fa.category_not_found", "Asset category '" + code + "' not found."); }

    public static Error categoryCodeTaken(String code) { return Error.conflict("fa.category_code_taken", "Asset category '" + code + "' already exists."); }

    public static Error categoryInactive(String code) { return Error.rule("fa.category_inactive", "Asset category '" + code + "' is inactive."); }

    public static Error categoryAlreadyInState(String code, boolean active) { return Error.conflict(active ? "fa.category_already_active" : "fa.category_already_inactive", "Asset category '" + code + "' is already " + (active ? "active" : "inactive") + "."); }

    public static Error accountNotFound(String code) { return Error.notFound("fa.account_not_found", "GL account '" + code + "' not found."); }

    public static Error accountInactive(String code) { return Error.rule("fa.account_inactive", "GL account '" + code + "' is inactive."); }

    public static Error accountWrongType(String code, String expected) { return Error.rule("fa.account_wrong_type", "GL account '" + code + "' must be " + expected + "."); }

    public static Error assetNotFound(UUID id) { return Error.notFound("fa.asset_not_found", "Asset '" + id + "' not found."); }

    public static Error assetAlreadyPosted(String number) { return Error.conflict("fa.asset_posted", "Asset " + number + " is already in the ledger; its cost and dates can no longer change."); }

    public static Error assetNotInService(String number) { return Error.rule("fa.asset_not_in_service", "Asset " + number + " is not in service (not yet posted, or disposed)."); }

    public static Error depreciationDue(String number, LocalDate through) { return Error.rule("fa.depreciation_due", "Asset " + number + " still has depreciation due up to " + month(through) + "; run depreciation first."); }

    public static Error disposalDateInvalid(String number) { return Error.validation("fa.disposal_date_invalid", "Disposal date for " + number + " must be on or after acquisition and not before a month already depreciated."); }

    public static Error disposalOpen(String number) { return Error.conflict("fa.disposal_open", "Asset " + number + " already has a disposal waiting."); }

    public static Error depreciationTooLarge(String number) { return Error.rule("fa.depreciation_too_large", "Depreciation would take asset " + number + " below its residual value."); }

    public static Error runOutOfSequence(LocalDate expected) { return Error.rule("fa.run_out_of_sequence", "Depreciation runs go month by month: the next run is " + month(expected) + "."); }

    public static Error nothingToDepreciate(LocalDate month) { return Error.rule("fa.nothing_to_depreciate", "No asset has depreciation due for " + month(month) + "."); }

    public static Error runNotFound(UUID id) { return Error.notFound("fa.run_not_found", "Depreciation run '" + id + "' not found."); }

    public static Error disposalNotFound(UUID id) { return Error.notFound("fa.disposal_not_found", "Disposal '" + id + "' not found."); }

    public static Error notPostable(String number) { return Error.conflict("fa.not_postable", number + " is not approved or is already posted."); }

    public static Error postingFailed(String number, String reason) { return Error.rule("fa.posting_failed", number + " is approved but the ledger refused it: " + reason + " Fix the cause, then post again."); }

    public static Error adjustmentAmountInvalid(String number) { return Error.validation("fa.adjustment_amount_invalid", "Asset " + number + ": the amount must be above 0, within the currency's decimals; an impairment cannot take it below its residual value."); }

    public static Error adjustmentDateInvalid(String number) { return Error.validation("fa.adjustment_date_invalid", "Adjustment date for " + number + " must be on or after acquisition and not in a month already depreciated."); }

    public static Error adjustmentNotFound(UUID id) { return Error.notFound("fa.adjustment_not_found", "Asset adjustment '" + id + "' not found."); }

    public static Error adjustmentOpen(String number) { return Error.conflict("fa.adjustment_open", "Asset " + number + " has an adjustment waiting; finish it first."); }

    public static Error transferInvalid(String number) { return Error.validation("fa.transfer_invalid", "Asset " + number + ": give a new location (max 100) different from the current one; disposed assets do not move."); }

    private static String month(LocalDate date) { return date.toString().substring(0, 7); }
}
