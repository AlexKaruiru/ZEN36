package com.zen36.inventory.domain;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** Same codes and messages as InvErrors in .NET. */
public final class InvErrors {

    private InvErrors() { }

    public static final Error CODE_INVALID = Error.validation("inv.code_invalid", "Code: letters, digits, '.', '_' or '-', max 30.");

    public static final Error NAME_REQUIRED = Error.validation("inv.name_required", "Name is required (max 200).");

    public static final Error UNIT_REQUIRED = Error.validation("inv.unit_required", "Unit of measure is required (max 20), e.g. pcs, kg, litre.");

    public static final Error ACCOUNTS_REQUIRED = Error.validation("inv.accounts_required", "Inventory and adjustment accounts are required (max 20).");

    public static final Error REORDER_LEVEL_INVALID = Error.validation("inv.reorder_level_invalid", "Reorder level must be 0 or more.");

    public static final Error PRICE_INVALID = Error.validation("inv.price_invalid", "Price: more than 0, at most 2 decimals.");

    public static final Error PACK_INVALID = Error.validation("inv.pack_invalid",
        "Packs: at most 10, each with its own name (max 20, not the unit's) and a quantity above 0 with at most 3 decimals.");

    public static final Error BARCODE_INVALID = Error.validation("inv.barcode_invalid", "Barcodes: at most 20 per item, each once, 1 to 50 characters without spaces.");

    public static Error barcodeTaken(String code, String item) { return Error.conflict("inv.barcode_taken", "'" + code + "' already belongs to item " + item + "."); }

    public static Error groupNotFound(String code) { return Error.notFound("inv.group_not_found", "Item group " + code + " was not found or is not in use."); }

    public static Error groupExists(String code) { return Error.conflict("inv.group_exists", "Item group " + code + " already exists."); }

    public static final Error OFFER_NAME_INVALID = Error.validation("inv.offer_name_invalid", "An offer needs a name of at most 60 characters: customers read it on the receipt.");

    public static final Error OFFER_VALUE_INVALID = Error.validation("inv.offer_value_invalid",
        "Give the value (above 0, at most 2 decimals, a percentage at most 100) and the quantities (whole, 1 to 1000; a set for one price has 2 or more).");

    public static final Error OFFER_TIME_INVALID = Error.validation("inv.offer_time_invalid", "The last day cannot be before the first, and the hours must end after they begin.");

    public static final Error OFFER_TOO_WIDE = Error.validation("inv.offer_too_wide", "An offer names at most 500 items and groups; use a group, or everything.");

    public static Error offerNotFound(UUID id) { return Error.notFound("inv.offer_not_found", "Offer " + id + " was not found."); }

    public static Error offerStopped(String code) { return Error.rule("inv.offer_stopped", "Offer " + code + " was stopped. Make a new one."); }

    public static Error offerNotRunning(String code) { return Error.rule("inv.offer_not_running", "Offer " + code + " is not approved or was stopped already."); }

    public static Error taxCodeUnusable(String code) {
        return Error.rule("inv.tax_code_unusable", "Tax code " + code + " does not exist, is not approved or has no account for sales.");
    }

    public static final Error LINES_REQUIRED = Error.validation("inv.lines_required", "A stock document needs at least one line, at most 500, each item at most once.");

    public static final Error QUANTITY_INVALID = Error.validation("inv.quantity_invalid", "Quantity must be above 0 (a count may be 0), with at most 4 decimals.");

    public static final Error UNIT_COST_INVALID = Error.validation("inv.unit_cost_invalid", "Unit cost must be 0 or more, with at most 6 decimals.");

    public static final Error CONTRA_ACCOUNT_REQUIRED = Error.validation("inv.contra_account_required", "Receipts need the account credited (payables clearing, bank, opening balances); issues need the account debited (expense, WIP).");

    public static final Error TRANSFER_WAREHOUSES_INVALID = Error.validation("inv.transfer_warehouses_invalid", "A transfer needs a different destination warehouse.");

    public static final Error TO_WAREHOUSE_NOT_ALLOWED = Error.validation("inv.to_warehouse_not_allowed", "Only transfers have a destination warehouse.");

    public static final Error REFERENCE_TOO_LONG = Error.validation("inv.reference_too_long", "Reference max 50, notes max 500.");

    public static final Error SOURCE_INVALID = Error.validation("inv.source_invalid", "Source key (max 100) and approver are required.");

    public static Error sourceRace(String key) { return Error.conflict("inv.source_race", "Stock for " + key + " is being received by another request; try again."); }

    public static Error itemNotFound(String code) { return Error.notFound("inv.item_not_found", "Item " + code + " was not found."); }

    public static final Error WEIGHT_INVALID = Error.validation("inv.weight_invalid", "Weight: more than 0 kg, at most 6 decimals.");

    public static final Error COST_CHANGE_INVALID = Error.validation("inv.cost_change_invalid", "Costs are added to stock by a landed cost in Procurement, not here.");

    public static Error itemIdNotFound(UUID id) { return Error.notFound("inv.item_not_found", "Item " + id + " was not found."); }

    public static Error itemExists(String code) { return Error.conflict("inv.item_exists", "Item " + code + " already exists."); }

    public static Error itemInactive(String code) { return Error.rule("inv.item_inactive", "Item " + code + " is inactive."); }

    public static Error itemHasStock(String code) { return Error.rule("inv.item_has_stock", "Item " + code + " has stock: its accounts and the keeping of batches cannot change, and it cannot be deactivated."); }

    public static Error warehouseNotFound(String code) { return Error.notFound("inv.warehouse_not_found", "Warehouse " + code + " was not found."); }

    public static Error warehouseExists(String code) { return Error.conflict("inv.warehouse_exists", "Warehouse " + code + " already exists."); }

    public static Error warehouseInactive(String code) { return Error.rule("inv.warehouse_inactive", "Warehouse " + code + " is inactive."); }

    public static Error warehouseIsTransit(String code) {
        return Error.rule("inv.warehouse_is_transit", code + " holds goods on the way between warehouses: it cannot be chosen or deactivated.");
    }

    public static final Error TRAVELS_INVALID = Error.validation("inv.travels_invalid", "Only a transfer can travel and be received on arrival.");

    public static Error notTravelling(String number) { return Error.rule("inv.not_travelling", number + " has no goods on the way."); }

    public static Error arrivalWarehouse(String from, String to) { return Error.rule("inv.arrival_warehouse", "These goods arrive in " + to + ", or go back to " + from + "."); }

    public static Error arrivalTooEarly(String number, java.time.LocalDate sent) {
        return Error.rule("inv.arrival_too_early", number + " left on " + sent + ": its goods cannot arrive before that.");
    }

    public static final Error ARRIVAL_INVALID = Error.validation("inv.arrival_invalid",
        "Give each item once with what came in, what is missing or both: 0 or more, with at most 4 decimals. Batches add up to their item.");

    public static Error arrivalTooMuch(String item, java.math.BigDecimal left) {
        return Error.rule("inv.arrival_too_much", "Item " + item + ": only " + (left.signum() == 0 ? "0" : left.stripTrailingZeros().toPlainString())
            + " is still on the way. Enter what is over with a stock count.");
    }

    public static Error warehouseHasStock(String code) { return Error.rule("inv.warehouse_has_stock", "Warehouse " + code + " has stock and cannot be deactivated."); }

    public static Error documentNotFound(UUID id) { return Error.notFound("inv.document_not_found", "Stock document " + id + " was not found."); }

    public static Error unitCostRequired(String item) { return Error.validation("inv.unit_cost_required", "Item " + item + ": receipts need a unit cost."); }

    public static Error unitCostNotAllowed(String item) { return Error.validation("inv.unit_cost_not_allowed", "Item " + item + ": only receipts and counts take a unit cost."); }

    public static Error insufficientStock(String item, String warehouse, BigDecimal onHand, BigDecimal wanted) { return Error.rule("inv.insufficient_stock", "Item " + item + " in " + warehouse + ": " + onHand.toPlainString() + " on hand, " + wanted.toPlainString() + " needed. Negative stock is not allowed."); }

    public static Error countCostUnknown(String item, String warehouse) { return Error.rule("inv.count_cost_unknown", "Item " + item + " in " + warehouse + " has no stock to take a cost from: give the counted line a unit cost."); }

    public static Error backDated(String item, String warehouse, LocalDate last) { return Error.rule("inv.back_dated", "Item " + item + " in " + warehouse + " already has movements up to " + last + ": stock posts in date order."); }

    public static Error batchNotFound(String item, String batch) { return Error.notFound("inv.batch_not_found", "Item " + item + " has no batch " + batch + "."); }

    public static Error batchesRequired(String item) { return Error.validation("inv.batches_required", "Item " + item + " is kept in batches: give the batch numbers."); }

    public static Error batchesNotAllowed(String item) { return Error.validation("inv.batches_not_allowed", "Item " + item + " is not kept in batches."); }

    public static Error batchesInvalid(String item) { return Error.validation("inv.batches_invalid", "Item " + item + ": each batch once, with a number of at most 50 characters and a quantity; together they must be the quantity of the line."); }

    public static Error batchAlreadyExpired(String item, String batch, LocalDate expiry) { return Error.rule("inv.batch_already_expired", "Item " + item + " batch " + batch + " expired on " + expiry + ": it cannot be received."); }

    public static Error batchExpiryDiffers(String item, String batch, LocalDate expiry) { return Error.rule("inv.batch_expiry_differs", "Item " + item + " batch " + batch + " is known with " + (expiry == null ? "no expiry date" : "expiry date " + expiry) + ". One batch has one expiry date."); }

    public static Error batchShort(String item, String batch, String warehouse, BigDecimal onHand, BigDecimal wanted) { return Error.rule("inv.batch_short", "Item " + item + " batch " + batch + " in " + warehouse + ": " + plain(onHand) + " on hand, " + plain(wanted) + " needed."); }

    public static Error batchesGone(String item, String warehouse) { return Error.rule("inv.batches_gone", "Item " + item + " in " + warehouse + ": not enough is left of the batches that came in with this receipt."); }

    public static Error restExpired(String item, String warehouse, BigDecimal inDate, BigDecimal wanted) { return Error.rule("inv.rest_expired", "Item " + item + " in " + warehouse + ": " + plain(inDate) + " not expired, " + plain(wanted) + " needed. The rest has expired."); }

    private static String plain(BigDecimal quantity) { return quantity.signum() == 0 ? "0" : quantity.stripTrailingZeros().toPlainString(); }

    public static Error kindFixed(String number) { return Error.rule("inv.kind_fixed", number + " cannot become another kind of document. Reject it and enter a new one."); }

    public static Error notPostable(String number) { return Error.conflict("inv.not_postable", number + " is not approved or is already posted."); }

    public static Error postingFailed(String number, String reason) { return Error.rule("inv.posting_failed", number + " is approved but the ledger refused it: " + reason + " Fix the cause, then post again."); }

    public static Error accountNotFound(String code) { return Error.rule("inv.account_not_found", "GL account " + code + " was not found."); }

    public static Error accountInactive(String code) { return Error.rule("inv.account_inactive", "GL account " + code + " is inactive."); }

    public static Error accountWrongType(String code, String wanted) { return Error.rule("inv.account_wrong_type", "GL account " + code + " must be " + wanted + "."); }
}
