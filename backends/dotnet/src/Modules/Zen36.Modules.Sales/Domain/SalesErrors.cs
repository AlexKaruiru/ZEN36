using Zen36.SharedKernel;

namespace Zen36.Modules.Sales.Domain;

public static class SalesErrors
{
    public static readonly Error LinesRequired = Error.Validation("sales.lines_required", "A document needs 1 to 200 lines.");

    public static readonly Error ReferenceTooLong = Error.Validation("sales.reference_too_long", "Reference max 50, notes max 500, sales invoice number max 50.");

    public static readonly Error DatesInvalid = Error.Validation("sales.dates_invalid", "The expected date cannot be before the order date.");

    public static readonly Error WarehouseRequired = Error.Validation("sales.warehouse_required", "Orders with stock items need the warehouse they are delivered from.");

    public static readonly Error CostOfSalesAccountNotSet = Error.Rule(
        "sales.cost_of_sales_account_not_set", "Set Sales:CostOfSalesAccountCode (an Expense account) before delivering stock items.");


    public static readonly Error DiscountInvalid = Error.Validation("sales.discount_invalid", "A discount is 0 to 100 percent, with at most 2 decimals.");

    public static readonly Error PriceListInvalid = Error.Validation(
        "sales.price_list_invalid", "A price list needs a code (1 to 20 letters, digits, '-' or '_'), a name (max 100) and a currency.");

    public static readonly Error PriceListIsFixed = Error.Validation("sales.price_list_currency", "The price list must be active and in the customer's currency.");

    public static readonly Error PricesRequired = Error.Validation("sales.prices_required", "Send 1 to 2,000 prices at a time.");

    public static readonly Error ValidUntilInvalid = Error.Validation("sales.valid_until_invalid", "The last day cannot be before the quote or today, and extending must make it later.");

    public static readonly Error QuoteNeedsName = Error.Validation("sales.quote_needs_name", "Choose a customer, or say who the quote is for (max 200) and in which currency.");

    public static readonly Error DeclineReasonRequired = Error.Validation("sales.decline_reason_required", "Say why it was declined (max 200).");

    public static Error PriceInvalid(string item) =>
        Error.Validation("sales.price_invalid", $"{item}: a price is 0 or more (6 decimals), from a quantity of 0 or more (4 decimals).");

    public static Error PriceListNotFound(string code) => Error.NotFound("sales.price_list_not_found", $"Price list {code} was not found.");

    public static Error PriceListExists(string code) => Error.Conflict("sales.price_list_exists", $"Price list {code} already exists.");

    public static Error PriceNotFound(Guid id) => Error.NotFound("sales.price_not_found", $"Price {id} was not found.");

    public static Error QuoteNotFound(Guid id) => Error.NotFound("sales.quote_not_found", $"Quote {id} was not found.");

    public static Error QuoteNotOpen(string number) => Error.Rule("sales.quote_not_open", $"Quote {number} is not approved and open.");

    public static Error QuoteExpired(string number, DateOnly day) => Error.Rule("sales.quote_expired", $"Quote {number} was valid until {day:yyyy-MM-dd}. Extend it first.");

    public static Error QuoteForOther(string number, string customer, string currency) =>
        Error.Rule("sales.quote_for_other", $"Quote {number} is for {customer} in {currency}: the order must be for the same.");

    public static Error LineInvalid(int lineNo) => Error.Validation(
        "sales.line_invalid", $"Line {lineNo}: give an income account (and an item code for stock), a description (max 200), quantity above 0 (4 decimals) and unit price 0 or more (6 decimals).");

    public static Error CustomerNotFound(string code) => Error.NotFound("sales.customer_not_found", $"Customer {code} was not found.");

    public static Error CustomerInactive(string code) => Error.Rule("sales.customer_inactive", $"Customer {code} is inactive.");


    public static Error ItemNotFound(string code) => Error.NotFound("sales.item_not_found", $"Item {code} was not found in inventory.");

    public static Error ItemInactive(string code) => Error.Rule("sales.item_inactive", $"Item {code} is inactive.");

    public static Error WarehouseNotFound(string code) => Error.NotFound("sales.warehouse_not_found", $"Warehouse {code} was not found or is inactive.");

    public static Error OrderNotFound(Guid id) => Error.NotFound("sales.order_not_found", $"Sales order {id} was not found.");

    public static Error OrderNotOpen(string number) => Error.Rule("sales.order_not_open", $"Sales order {number} is not approved and open.");

    public static Error OrderHasDeliveries(string number) => Error.Rule("sales.order_has_deliveries", $"Sales order {number} has deliveries: close it instead of cancelling.");

    public static Error OrderLineNotFound(string number, int lineNo) => Error.Validation("sales.order_line_not_found", $"Sales order {number} has no line {lineNo}.");

    public static Error OverDelivery(string number, int lineNo, decimal open) =>
        Error.Rule("sales.over_delivery", $"{number} line {lineNo}: only {open:0.####} still to deliver.");

    public static Error OverInvoice(string number, int lineNo, decimal open) =>
        Error.Rule("sales.over_invoice", $"{number} line {lineNo}: only {open:0.####} delivered and not yet invoiced.");

    public static Error PriceMismatch(string number, int lineNo, decimal ordered) =>
        Error.Rule("sales.price_mismatch", $"{number} line {lineNo}: invoice price must equal the order price {ordered}.");

    public static Error DeliveryOpen(string number) => Error.Conflict("sales.delivery_open", $"Sales order {number} already has a delivery waiting; finish it first.");

    public static readonly Error ReturnReasonRequired = Error.Validation("sales.return_reason_required", "Say why it came back (max 200).");

    public static readonly Error ReturnTooEarly = Error.Validation("sales.return_too_early", "The return cannot be dated before its delivery or invoice.");

    public static Error NotDelivered(string number) => Error.Rule("sales.not_delivered", $"{number} is not posted, so nothing of it can come back.");

    public static Error OverReturn(string number, int lineNo, decimal open) =>
        Error.Rule("sales.over_return", $"{number} line {lineNo}: only {open:0.####} delivered and not returned yet.");

    public static Error ReturnNeedsInvoice(string number, int lineNo, decimal open) =>
        Error.Rule("sales.return_needs_invoice", $"{number} line {lineNo}: only {open:0.####} is not invoiced yet. For what was invoiced, choose the invoice to credit.");

    public static Error OverCredit(string number, int lineNo, decimal open) =>
        Error.Rule("sales.over_credit", $"{number} line {lineNo}: only {open:0.####} invoiced and not returned yet.");

    public static Error ReturnOpen(string number) => Error.Conflict("sales.return_open", $"Sales order {number} already has a return waiting; finish it first.");

    public static Error ReturnNotFound(Guid id) => Error.NotFound("sales.return_not_found", $"Return {id} was not found.");

    public static Error ReturnPostingFailed(string number, string reason) =>
        Error.Rule("sales.return_posting_failed", $"{number} is approved but could not be booked: {reason} Fix the cause, then post again.");

    public static Error DeliveryNotFound(Guid id) => Error.NotFound("sales.delivery_not_found", $"Delivery {id} was not found.");

    public static Error InvoiceNotFound(Guid id) => Error.NotFound("sales.invoice_not_found", $"Sales invoice {id} was not found.");


    public static Error CreditStopped(string customer, string reason) =>
        Error.Rule("sales.credit_stopped", $"{customer}: {reason} Someone with the right to allow it can approve the order anyway.");

    public static readonly Error CreditNotAllowed = Error.Forbidden("sales.credit_not_allowed", "You may not approve an order for a customer who owes too much or pays too late.");

    public static readonly Error CreditReasonRequired = Error.Validation("sales.credit_reason_required", "Say in the remarks why this customer may order all the same.");

    public static Error NotPostable(string number) => Error.Conflict("sales.not_postable", $"{number} is not approved or is already posted.");

    public static Error PostingFailed(string number, string reason) =>
        Error.Rule("sales.posting_failed", $"{number} is approved but inventory refused it (e.g. not enough stock): {reason} Fix the cause, then post again.");

    public static Error AccountNotFound(string code) => Error.Rule("sales.account_not_found", $"GL account {code} was not found.");

    public static Error AccountInactive(string code) => Error.Rule("sales.account_inactive", $"GL account {code} is inactive.");

    public static Error AccountWrongType(string code, string wanted) => Error.Rule("sales.account_wrong_type", $"GL account {code} must be {wanted}.");
}
