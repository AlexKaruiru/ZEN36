package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.List;
import java.util.UUID;

/** Same codes and messages as PosErrors in .NET. */
public final class PosErrors {

    private PosErrors() { }

    public static final Error TEXT_INVALID = Error.validation("pos.text_invalid", "Codes 1 to 20 characters (letters, digits, - _); names 1 to 100; references 100; reasons 500.");

    public static final Error AMOUNT_INVALID = Error.validation("pos.amount_invalid", "Amounts and prices are 0 or more with at most 2 decimals; quantities above 0 with at most 4 decimals.");

    public static final Error SALE_EMPTY = Error.validation("pos.sale_empty", "A sale needs at least one line and one payment.");

    public static final Error HELD_SALE_EMPTY = Error.validation("pos.held_sale_empty", "A held sale needs 1 to 500 lines.");

    public static final Error HELD_SALE_GONE = Error.conflict("pos.held_sale_gone", "This sale was already recalled or discarded.");

    public static Error heldSaleNotFound(UUID id) { return Error.notFound("pos.held_sale_not_found", "Held sale " + id + " was not found."); }

    public static final Error CASH_MOVEMENT_VOIDED = Error.rule("pos.cash_movement_voided", "This is already voided.");

    public static Error cashMovementNotFound(UUID id) { return Error.notFound("pos.cash_movement_not_found", "Cash movement " + id + " was not found."); }

    public static Error cashReasonNotFound(String code) { return Error.notFound("pos.cash_reason_not_found", "Cash reason " + code + " was not found or is inactive."); }

    public static Error cashReasonExists(String code) { return Error.conflict("pos.cash_reason_exists", "Cash reason " + code + " already exists."); }

    public static Error cashReasonAccountInvalid(String code) {
        return Error.rule("pos.cash_reason_account_invalid", "GL account " + code + " must exist, be active and not be a till's own cash account.");
    }

    public static Error cashOverLimit(String reason, BigDecimal limit) { return Error.rule("pos.cash_over_limit", "At most " + money(limit) + " at one time for \"" + reason + "\"."); }

    public static final Error CASH_ACCOUNT_RULE = Error.validation("pos.cash_account_rule", "Cash methods use the till's cash account (no account); other methods need one.");

    public static Error underpaid(BigDecimal total, BigDecimal paid) { return Error.rule("pos.underpaid", "Paid " + money(paid) + " is less than the total " + money(total) + "."); }

    public static Error changeWithoutCash(BigDecimal change) { return Error.rule("pos.change_without_cash", "Change " + money(change) + " can only come from cash tendered."); }

    public static Error tillNotFound(String code) { return Error.notFound("pos.till_not_found", "Till " + code + " was not found or is inactive."); }

    public static Error tillExists(String code) { return Error.conflict("pos.till_exists", "Till " + code + " already exists."); }

    public static Error methodNotFound(String code) { return Error.notFound("pos.method_not_found", "Payment method " + code + " was not found or is inactive."); }

    public static Error methodExists(String code) { return Error.conflict("pos.method_exists", "Payment method " + code + " already exists."); }

    public static Error shiftNotFound(UUID id) { return Error.notFound("pos.shift_not_found", "Shift " + id + " was not found."); }

    public static Error shiftNotYours(String number) { return Error.forbidden("pos.shift_not_yours", "Shift " + number + " belongs to another cashier."); }

    public static final Error CASHIER_NOT_YOU = Error.forbidden("pos.cashier_not_you", "You can open a shift only in your own name.");

    public static Error shiftOpenOnTill(String till) { return Error.conflict("pos.shift_open_on_till", "Till " + till + " already has an open shift."); }

    public static Error shiftClosed(String number) { return Error.rule("pos.shift_closed", "Shift " + number + " is closed."); }

    public static Error shiftNotClosed(String number) { return Error.rule("pos.shift_not_closed", "Shift " + number + " has not been counted and closed yet."); }

    public static Error saleNotFound(UUID id) { return Error.notFound("pos.sale_not_found", "Sale " + id + " was not found."); }

    public static Error saleVoided(String number) { return Error.rule("pos.sale_voided", "Sale " + number + " is already voided."); }

    public static Error saleTimeInvalid(String shift) { return Error.rule("pos.sale_time_invalid", "The sale time must fall inside shift " + shift + " (not before it opened, not in the future)."); }

    public static Error itemsNotFound(List<String> codes) { return Error.notFound("pos.items_not_found", "Items not found or inactive: " + String.join(", ", codes) + "."); }

    public static Error packNotFound(String item, String pack) { return Error.notFound("pos.pack_not_found", "Item " + item + " has no pack '" + pack + "'."); }

    public static Error priceFixed(String item, BigDecimal price) {
        return Error.rule("pos.price_fixed", "Item " + item + " sells at " + money(price) + " with its own tax; you may not change that.");
    }

    public static Error warehouseNotFound(String code) { return Error.notFound("pos.warehouse_not_found", "Warehouse " + code + " was not found or is inactive."); }

    public static Error accountInvalid(String code) { return Error.rule("pos.account_invalid", "GL account " + code + " must exist, be active and be an Asset account."); }

    private static String money(BigDecimal amount) { return amount.setScale(2, RoundingMode.HALF_UP).toPlainString(); }

    static boolean codeFits(String code) {
        return !unfit(code, 20) && code.trim().chars().allMatch(c -> Character.isLetterOrDigit(c) || c == '-' || c == '_');
    }

    /** 0 or more, at most 2 decimals. */
    static boolean isMoney(BigDecimal amount) { return amount.signum() >= 0 && fits(amount, 2); }
}
