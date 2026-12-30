package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.plain;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** Same codes and messages as SalesErrors in .NET. */
public final class SalesErrors {

    private SalesErrors() { }

    public static final Error LINES_REQUIRED = Error.validation("sales.lines_required", "A document needs 1 to 200 lines.");

    public static final Error REFERENCE_TOO_LONG = Error.validation("sales.reference_too_long", "Reference max 50, notes max 500, sales invoice number max 50.");

    public static final Error DATES_INVALID = Error.validation("sales.dates_invalid", "The expected date cannot be before the order date.");

    public static final Error WAREHOUSE_REQUIRED = Error.validation("sales.warehouse_required", "Orders with stock items need the warehouse they are delivered from.");

    public static final Error COST_OF_SALES_ACCOUNT_NOT_SET = Error.rule("sales.cost_of_sales_account_not_set", "Set Sales:CostOfSalesAccountCode (an Expense account) before delivering stock items.");

    public static final Error DISCOUNT_INVALID = Error.validation("sales.discount_invalid", "A discount is 0 to 100 percent, with at most 2 decimals.");

    public static final Error PRICE_LIST_INVALID = Error.validation("sales.price_list_invalid", "A price list needs a code (1 to 20 letters, digits, '-' or '_'), a name (max 100) and a currency.");

    public static final Error PRICE_LIST_IS_FIXED = Error.validation("sales.price_list_currency", "The price list must be active and in the customer's currency.");

    public static final Error PRICES_REQUIRED = Error.validation("sales.prices_required", "Send 1 to 2,000 prices at a time.");

    public static final Error VALID_UNTIL_INVALID = Error.validation("sales.valid_until_invalid", "The last day cannot be before the quote or today, and extending must make it later.");

    public static final Error QUOTE_NEEDS_NAME = Error.validation("sales.quote_needs_name", "Choose a customer, or say who the quote is for (max 200) and in which currency.");

    public static final Error DECLINE_REASON_REQUIRED = Error.validation("sales.decline_reason_required", "Say why it was declined (max 200).");

    public static Error priceInvalid(String item) { return Error.validation("sales.price_invalid", item + ": a price is 0 or more (6 decimals), from a quantity of 0 or more (4 decimals)."); }

    public static Error priceListNotFound(String code) { return Error.notFound("sales.price_list_not_found", "Price list " + code + " was not found."); }

    public static Error priceListExists(String code) { return Error.conflict("sales.price_list_exists", "Price list " + code + " already exists."); }

    public static Error priceNotFound(UUID id) { return Error.notFound("sales.price_not_found", "Price " + id + " was not found."); }

    public static Error quoteNotFound(UUID id) { return Error.notFound("sales.quote_not_found", "Quote " + id + " was not found."); }

    public static Error quoteNotOpen(String number) { return Error.rule("sales.quote_not_open", "Quote " + number + " is not approved and open."); }

    public static Error quoteExpired(String number, LocalDate day) { return Error.rule("sales.quote_expired", "Quote " + number + " was valid until " + day + ". Extend it first."); }

    public static Error quoteForOther(String number, String customer, String currency) { return Error.rule("sales.quote_for_other", "Quote " + number + " is for " + customer + " in " + currency + ": the order must be for the same."); }

    public static Error lineInvalid(int lineNo) { return Error.validation("sales.line_invalid", "Line " + lineNo + ": give an income account (and an item code for stock), a description (max 200), quantity above 0 (4 decimals) and unit price 0 or more (6 decimals)."); }

    public static Error customerNotFound(String code) { return Error.notFound("sales.customer_not_found", "Customer " + code + " was not found."); }

    public static Error customerInactive(String code) { return Error.rule("sales.customer_inactive", "Customer " + code + " is inactive."); }

    public static Error itemNotFound(String code) { return Error.notFound("sales.item_not_found", "Item " + code + " was not found in inventory."); }

    public static Error itemInactive(String code) { return Error.rule("sales.item_inactive", "Item " + code + " is inactive."); }

    public static Error warehouseNotFound(String code) { return Error.notFound("sales.warehouse_not_found", "Warehouse " + code + " was not found or is inactive."); }

    public static Error orderNotFound(UUID id) { return Error.notFound("sales.order_not_found", "Sales order " + id + " was not found."); }

    public static Error orderNotOpen(String number) { return Error.rule("sales.order_not_open", "Sales order " + number + " is not approved and open."); }

    public static Error orderHasDeliveries(String number) { return Error.rule("sales.order_has_deliveries", "Sales order " + number + " has deliveries: close it instead of cancelling."); }

    public static Error orderLineNotFound(String number, int lineNo) { return Error.validation("sales.order_line_not_found", "Sales order " + number + " has no line " + lineNo + "."); }

    public static Error overDelivery(String number, int lineNo, BigDecimal open) { return Error.rule("sales.over_delivery", number + " line " + lineNo + ": only " + plain(open) + " still to deliver."); }

    public static Error overInvoice(String number, int lineNo, BigDecimal open) { return Error.rule("sales.over_invoice", number + " line " + lineNo + ": only " + plain(open) + " delivered and not yet invoiced."); }

    public static Error priceMismatch(String number, int lineNo, BigDecimal ordered) { return Error.rule("sales.price_mismatch", number + " line " + lineNo + ": invoice price must equal the order price " + ordered.toPlainString() + "."); }

    public static Error deliveryOpen(String number) { return Error.conflict("sales.delivery_open", "Sales order " + number + " already has a delivery waiting; finish it first."); }

    public static final Error RETURN_REASON_REQUIRED = Error.validation("sales.return_reason_required", "Say why it came back (max 200).");

    public static final Error RETURN_TOO_EARLY = Error.validation("sales.return_too_early", "The return cannot be dated before its delivery or invoice.");

    public static Error notDelivered(String number) { return Error.rule("sales.not_delivered", number + " is not posted, so nothing of it can come back."); }

    public static Error overReturn(String number, int lineNo, BigDecimal open) { return Error.rule("sales.over_return", number + " line " + lineNo + ": only " + plain(open) + " delivered and not returned yet."); }

    public static Error returnNeedsInvoice(String number, int lineNo, BigDecimal open) { return Error.rule("sales.return_needs_invoice", number + " line " + lineNo + ": only " + plain(open) + " is not invoiced yet. For what was invoiced, choose the invoice to credit."); }

    public static Error overCredit(String number, int lineNo, BigDecimal open) { return Error.rule("sales.over_credit", number + " line " + lineNo + ": only " + plain(open) + " invoiced and not returned yet."); }

    public static Error returnOpen(String number) { return Error.conflict("sales.return_open", "Sales order " + number + " already has a return waiting; finish it first."); }

    public static Error returnNotFound(UUID id) { return Error.notFound("sales.return_not_found", "Return " + id + " was not found."); }

    public static Error returnPostingFailed(String number, String reason) { return Error.rule("sales.return_posting_failed", number + " is approved but could not be booked: " + reason + " Fix the cause, then post again."); }

    public static Error deliveryNotFound(UUID id) { return Error.notFound("sales.delivery_not_found", "Delivery " + id + " was not found."); }

    public static Error invoiceNotFound(UUID id) { return Error.notFound("sales.invoice_not_found", "Sales invoice " + id + " was not found."); }

    public static final Error CREDIT_NOT_ALLOWED = Error.forbidden("sales.credit_not_allowed", "You may not approve an order for a customer who owes too much or pays too late.");

    public static final Error CREDIT_REASON_REQUIRED = Error.validation("sales.credit_reason_required", "Say in the remarks why this customer may order all the same.");

    public static Error creditStopped(String customer, String reason) {
        return Error.rule("sales.credit_stopped", customer + ": " + reason + " Someone with the right to allow it can approve the order anyway.");
    }

    public static Error notPostable(String number) { return Error.conflict("sales.not_postable", number + " is not approved or is already posted."); }

    public static Error postingFailed(String number, String reason) { return Error.rule("sales.posting_failed", number + " is approved but inventory refused it (e.g. not enough stock): " + reason + " Fix the cause, then post again."); }

    public static Error accountNotFound(String code) { return Error.rule("sales.account_not_found", "GL account " + code + " was not found."); }

    public static Error accountInactive(String code) { return Error.rule("sales.account_inactive", "GL account " + code + " is inactive."); }

    public static Error accountWrongType(String code, String wanted) { return Error.rule("sales.account_wrong_type", "GL account " + code + " must be " + wanted + "."); }
}
