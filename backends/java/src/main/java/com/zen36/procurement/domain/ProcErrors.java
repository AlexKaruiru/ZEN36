package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.plain;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.util.UUID;

/** Same codes and messages as ProcErrors in .NET. */
public final class ProcErrors {

    private ProcErrors() { }

    public static final Error LINES_REQUIRED = Error.validation("proc.lines_required", "A document needs 1 to 200 lines.");

    public static final Error REFERENCE_TOO_LONG = Error.validation("proc.reference_too_long", "Reference max 50, notes max 500, supplier invoice number max 50.");

    public static final Error DATES_INVALID = Error.validation("proc.dates_invalid", "The expected date cannot be before the order date.");

    public static final Error WAREHOUSE_REQUIRED = Error.validation("proc.warehouse_required", "Orders with stock items need the warehouse they are received into.");

    public static final Error GRNI_ACCOUNT_NOT_SET = Error.rule("proc.grni_account_not_set", "Set Procurement:GoodsReceivedNotInvoicedAccountCode (a Liability account) before receiving or invoicing stock items.");

    public static final Error SUPPLIER_INVOICE_NUMBER_REQUIRED = Error.validation("proc.supplier_invoice_number_required", "The supplier's invoice number is required (max 50).");

    public static Error landedCostNotFound(UUID id) { return Error.notFound("proc.landed_cost_not_found", "Landed cost " + id + " was not found."); }

    public static final Error LANDED_COST_RECEIPTS_INVALID = Error.validation("proc.landed_cost_receipts", "Choose 1 to 20 goods receipts, each once.");

    public static final Error LANDED_COST_ONE_WAREHOUSE = Error.rule("proc.landed_cost_one_warehouse", "Choose goods receipts into the same warehouse; share the costs of others apart.");

    public static final Error LANDED_COST_ONE_SHIPMENT = Error.rule("proc.landed_cost_one_shipment", "Choose goods receipts of one shipment; enter the costs of others apart.");

    public static Error shipmentNotFound(UUID id) { return Error.notFound("proc.shipment_not_found", "Shipment " + id + " was not found."); }

    public static final Error SHIPMENT_ORDERS_INVALID = Error.validation("proc.shipment_orders", "Choose 1 to 20 purchase orders, each once.");

    public static Error shipmentOrderReceived(String order) { return Error.rule("proc.shipment_order_received", "Goods of " + order + " were received from this shipment, so it stays on it."); }

    public static Error orderNotOnShipment(String order, String shipment) { return Error.rule("proc.order_not_on_shipment", order + " is not on shipment " + shipment + "."); }

    public static final Error SHIPMENT_TEXT_TOO_LONG = Error.validation("proc.shipment_text",
        "A text is too long: names up to 100, numbers up to 50, containers up to 200 and notes up to 500 characters.");

    public static final Error SHIPMENT_DATES_INVALID = Error.validation("proc.shipment_dates",
        "Goods cannot arrive or be cleared before they left, and the free days cannot end before they arrive.");

    public static final Error SHIPMENT_PAPERS_INVALID = Error.validation("proc.shipment_papers", "Enter up to 50 papers, each with a name (max 100) and maybe a number (max 50).");

    public static Error shipmentClosed(String number) { return Error.conflict("proc.shipment_closed", "Shipment " + number + " is closed. Open it again first."); }

    public static Error shipmentNotClosed(String number) { return Error.conflict("proc.shipment_not_closed", "Shipment " + number + " is not closed."); }

    public static Error shipmentChanged(String number, String by) {
        return Error.conflict("proc.shipment_changed", by + " changed " + number + " while you had it open. Load it again, then make your change.");
    }

    public static Error shipmentUnfinished(String number, String waiting) {
        return Error.rule("proc.shipment_unfinished", waiting + " of " + number + " is not finished yet: approve or reject it first.");
    }

    public static final Error LANDED_COST_TOO_EARLY = Error.validation("proc.landed_cost_too_early", "The date cannot be before the goods were received.");

    public static Error nothingInStockOf(String number) { return Error.rule("proc.nothing_in_stock_of", number + " brought nothing into stock that costs can be added to."); }

    public static final Error COSTS_REQUIRED = Error.validation("proc.costs_required", "Enter 1 to 50 costs.");

    public static Error costInvalid(int lineNo) { return Error.validation("proc.cost_invalid", "Cost " + lineNo + ": needs a description (max 200) and an amount above 0 with no more decimals than the currency has."); }

    public static Error costItemNotReceived(int lineNo, String item) { return Error.rule("proc.cost_item_not_received", "Cost " + lineNo + ": " + item + " is not on these goods receipts."); }

    public static Error weightMissing(String item) { return Error.rule("proc.weight_missing", item + " has no weight yet. Enter it on the item, or share by value or quantity."); }

    public static Error noValueToShareBy(int lineNo) { return Error.rule("proc.no_value_to_share_by", "Cost " + lineNo + ": these goods were free, so share it by quantity or weight."); }

    public static Error lineInvalid(int lineNo) { return Error.validation("proc.line_invalid", "Line " + lineNo + ": give an item code or an expense account (not both), a description (max 200), quantity above 0 (4 decimals) and unit price 0 or more (6 decimals)."); }

    public static Error supplierNotFound(String code) { return Error.notFound("proc.supplier_not_found", "Supplier " + code + " was not found."); }

    public static Error supplierInactive(String code) { return Error.rule("proc.supplier_inactive", "Supplier " + code + " is inactive."); }

    public static Error itemNotFound(String code) { return Error.notFound("proc.item_not_found", "Item " + code + " was not found in inventory."); }

    public static Error itemInactive(String code) { return Error.rule("proc.item_inactive", "Item " + code + " is inactive."); }

    public static Error warehouseNotFound(String code) { return Error.notFound("proc.warehouse_not_found", "Warehouse " + code + " was not found or is inactive."); }

    public static Error orderNotFound(UUID id) { return Error.notFound("proc.order_not_found", "Purchase order " + id + " was not found."); }

    public static Error orderNotOpen(String number) { return Error.rule("proc.order_not_open", "Purchase order " + number + " is not approved and open."); }

    public static Error orderHasReceipts(String number) { return Error.rule("proc.order_has_receipts", "Purchase order " + number + " has receipts: close it instead of cancelling."); }

    public static Error orderLineNotFound(String number, int lineNo) { return Error.validation("proc.order_line_not_found", "Purchase order " + number + " has no line " + lineNo + "."); }

    public static Error overReceipt(String number, int lineNo, BigDecimal open) { return Error.rule("proc.over_receipt", number + " line " + lineNo + ": only " + plain(open) + " still to receive."); }

    public static Error overInvoice(String number, int lineNo, BigDecimal open) { return Error.rule("proc.over_invoice", number + " line " + lineNo + ": only " + plain(open) + " received and not yet invoiced (3-way match)."); }

    public static Error priceMismatch(String number, int lineNo, BigDecimal ordered) { return Error.rule("proc.price_mismatch", number + " line " + lineNo + ": invoice price must equal the order price " + ordered.toPlainString() + "."); }

    public static Error receiptOpen(String number) { return Error.conflict("proc.receipt_open", "Purchase order " + number + " already has a goods receipt waiting; finish it first."); }

    public static Error receiptNotFound(UUID id) { return Error.notFound("proc.receipt_not_found", "Goods receipt " + id + " was not found."); }

    public static final Error RETURN_REASON_REQUIRED = Error.validation("proc.return_reason_required", "Say why it goes back (max 200).");

    public static final Error RETURN_TOO_EARLY = Error.validation("proc.return_too_early", "The return cannot be dated before its goods receipt or invoice.");

    public static Error notReceived(String number) { return Error.rule("proc.not_received", number + " is not posted, so nothing of it can go back."); }

    public static Error overReturn(String number, int lineNo, BigDecimal open) { return Error.rule("proc.over_return", number + " line " + lineNo + ": only " + plain(open) + " received and not returned yet."); }

    public static Error returnNeedsInvoice(String number, int lineNo, BigDecimal open) { return Error.rule("proc.return_needs_invoice", number + " line " + lineNo + ": only " + plain(open) + " is not invoiced yet. For what was invoiced, choose the supplier invoice."); }

    public static Error overCredit(String number, int lineNo, BigDecimal open) { return Error.rule("proc.over_debit", number + " line " + lineNo + ": only " + plain(open) + " invoiced and not returned yet."); }

    public static Error returnOpen(String number) { return Error.conflict("proc.return_open", "Purchase order " + number + " already has a return waiting; finish it first."); }

    public static Error returnNotFound(UUID id) { return Error.notFound("proc.return_not_found", "Return " + id + " was not found."); }

    public static Error billNotPosted(String number) { return Error.rule("proc.bill_not_posted", "Bill " + number + " is not approved yet, so nothing can be taken off it."); }

    public static Error returnPostingFailed(String number, String reason) { return Error.rule("proc.return_posting_failed", number + " is approved but could not be booked: " + reason + " Fix the cause, then post again."); }

    public static Error invoiceNotFound(UUID id) { return Error.notFound("proc.invoice_not_found", "Supplier invoice " + id + " was not found."); }

    public static Error billDuplicate(String supplier, String number) { return Error.conflict("proc.bill_duplicate", "Supplier " + supplier + " invoice " + number + " is already booked."); }

    public static Error notPostable(String number) { return Error.conflict("proc.not_postable", number + " is not approved or is already posted."); }

    public static Error postingFailed(String number, String reason) { return Error.rule("proc.posting_failed", number + " is approved but inventory refused it: " + reason + " Fix the cause, then post again."); }

    public static Error accountNotFound(String code) { return Error.rule("proc.account_not_found", "GL account " + code + " was not found."); }

    public static Error accountInactive(String code) { return Error.rule("proc.account_inactive", "GL account " + code + " is inactive."); }

    public static Error accountWrongType(String code, String wanted) { return Error.rule("proc.account_wrong_type", "GL account " + code + " must be " + wanted + "."); }
}
