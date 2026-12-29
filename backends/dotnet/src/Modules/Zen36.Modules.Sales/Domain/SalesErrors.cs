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


    public static Error NotPostable(string number) => Error.Conflict("sales.not_postable", $"{number} is not approved or is already posted.");

    public static Error PostingFailed(string number, string reason) =>
        Error.Rule("sales.posting_failed", $"{number} is approved but inventory refused it (e.g. not enough stock): {reason} Fix the cause, then post again.");

    public static Error AccountNotFound(string code) => Error.Rule("sales.account_not_found", $"GL account {code} was not found.");

    public static Error AccountInactive(string code) => Error.Rule("sales.account_inactive", $"GL account {code} is inactive.");

    public static Error AccountWrongType(string code, string wanted) => Error.Rule("sales.account_wrong_type", $"GL account {code} must be {wanted}.");
}
