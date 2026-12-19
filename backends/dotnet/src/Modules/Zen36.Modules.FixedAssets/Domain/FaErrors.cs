using Zen36.SharedKernel;

namespace Zen36.Modules.FixedAssets.Domain;

public static class FaErrors
{
    public static readonly Error CategoryCodeInvalid = Error.Validation("fa.category_code_invalid", "Category code: letters, digits, '.', '_' or '-', max 20.");

    public static readonly Error NameRequired = Error.Validation("fa.name_required", "Name is required (max 200).");

    public static readonly Error MethodTermsInvalid = Error.Validation(
        "fa.method_terms_invalid", "Straight line needs a useful life of 1-1200 months; reducing balance needs an annual rate above 0 and up to 100%.");

    public static readonly Error AccountsRequired = Error.Validation("fa.accounts_required", "All four GL accounts are required.");

    public static readonly Error AssetAmountsInvalid = Error.Validation(
        "fa.asset_amounts_invalid", "Cost must be above 0, residual value 0 or more and below cost, opening depreciation 0 up to cost less residual, all within the currency's decimals.");

    public static readonly Error AssetDatesInvalid = Error.Validation(
        "fa.asset_dates_invalid", "Depreciation starts on the 1st of a month, not before the acquisition month. Opening depreciation needs 'depreciatedToMonth' (1st of a month, not before the start), and only then.");

    public static readonly Error FundingAccountRequired = Error.Validation("fa.funding_account_required", "Give the GL account the cost is credited to (bank, payables or clearing).");

    public static readonly Error ProceedsAccountRequired = Error.Validation("fa.proceeds_account_required", "Proceeds above 0 need the GL account they are received into.");

    public static readonly Error ProceedsInvalid = Error.Validation("fa.proceeds_invalid", "Proceeds must be 0 or more, within the currency's decimals.");

    public static readonly Error MonthInvalid = Error.Validation("fa.month_invalid", "Give the 1st of a month.");

    public static readonly Error RunPending = Error.Conflict("fa.run_pending", "A depreciation run or disposal is waiting for approval or posting; finish it first.");

    public static Error CategoryNotFound(string code) => Error.NotFound("fa.category_not_found", $"Asset category '{code}' not found.");

    public static Error CategoryCodeTaken(string code) => Error.Conflict("fa.category_code_taken", $"Asset category '{code}' already exists.");

    public static Error CategoryInactive(string code) => Error.Rule("fa.category_inactive", $"Asset category '{code}' is inactive.");

    public static Error CategoryAlreadyInState(string code, bool active) =>
        Error.Conflict(active ? "fa.category_already_active" : "fa.category_already_inactive", $"Asset category '{code}' is already {(active ? "active" : "inactive")}.");

    public static Error AccountNotFound(string code) => Error.NotFound("fa.account_not_found", $"GL account '{code}' not found.");

    public static Error AccountInactive(string code) => Error.Rule("fa.account_inactive", $"GL account '{code}' is inactive.");

    public static Error AccountWrongType(string code, string expected) => Error.Rule("fa.account_wrong_type", $"GL account '{code}' must be {expected}.");

    public static Error AssetNotFound(Guid id) => Error.NotFound("fa.asset_not_found", $"Asset '{id}' not found.");

    public static Error AssetAlreadyPosted(string number) => Error.Conflict("fa.asset_posted", $"Asset {number} is already in the ledger; its cost and dates can no longer change.");

    public static Error AssetNotInService(string number) => Error.Rule("fa.asset_not_in_service", $"Asset {number} is not in service (not yet posted, or disposed).");

    public static Error DepreciationDue(string number, DateOnly through) =>
        Error.Rule("fa.depreciation_due", $"Asset {number} still has depreciation due up to {through:yyyy-MM}; run depreciation first.");

    public static Error DisposalDateInvalid(string number) =>
        Error.Validation("fa.disposal_date_invalid", $"Disposal date for {number} must be on or after acquisition and not before a month already depreciated.");

    public static Error DisposalOpen(string number) => Error.Conflict("fa.disposal_open", $"Asset {number} already has a disposal waiting.");

    public static Error DepreciationTooLarge(string number) => Error.Rule("fa.depreciation_too_large", $"Depreciation would take asset {number} below its residual value.");

    public static Error RunOutOfSequence(DateOnly expected) => Error.Rule("fa.run_out_of_sequence", $"Depreciation runs go month by month: the next run is {expected:yyyy-MM}.");

    public static Error NothingToDepreciate(DateOnly month) => Error.Rule("fa.nothing_to_depreciate", $"No asset has depreciation due for {month:yyyy-MM}.");

    public static Error RunNotFound(Guid id) => Error.NotFound("fa.run_not_found", $"Depreciation run '{id}' not found.");

    public static Error DisposalNotFound(Guid id) => Error.NotFound("fa.disposal_not_found", $"Disposal '{id}' not found.");

    public static Error NotPostable(string number) => Error.Conflict("fa.not_postable", $"{number} is not approved or is already posted.");

    public static Error PostingFailed(string number, string reason) => Error.Rule("fa.posting_failed", $"{number} is approved but the ledger refused it: {reason} Fix the cause, then post again.");

    public static Error AdjustmentAmountInvalid(string number) =>
        Error.Validation("fa.adjustment_amount_invalid", $"Asset {number}: the amount must be above 0, within the currency's decimals; an impairment cannot take it below its residual value.");

    public static Error AdjustmentDateInvalid(string number) =>
        Error.Validation("fa.adjustment_date_invalid", $"Adjustment date for {number} must be on or after acquisition and not in a month already depreciated.");

    public static readonly Error AdjustmentFieldsRequired = Error.Validation(
        "fa.adjustment_fields_required", "Give the contra GL account (max 20) and a reason (max 200).");

    public static Error AdjustmentNotFound(Guid id) => Error.NotFound("fa.adjustment_not_found", $"Asset adjustment '{id}' not found.");

    public static Error AdjustmentOpen(string number) => Error.Conflict("fa.adjustment_open", $"Asset {number} has an adjustment waiting; finish it first.");

    public static Error TransferInvalid(string number) =>
        Error.Validation("fa.transfer_invalid", $"Asset {number}: give a new location (max 100) different from the current one; disposed assets do not move.");
}
