using Zen36.SharedKernel;

namespace Zen36.Modules.Procurement.Domain;

public static class ProcErrors
{
    public static readonly Error LinesRequired = Error.Validation("proc.lines_required", "A document needs 1 to 200 lines.");

    public static readonly Error ReferenceTooLong = Error.Validation("proc.reference_too_long", "Reference max 50, notes max 500, supplier invoice number max 50.");

    public static readonly Error DatesInvalid = Error.Validation("proc.dates_invalid", "The expected date cannot be before the order date.");

    public static readonly Error WarehouseRequired = Error.Validation("proc.warehouse_required", "Orders with stock items need the warehouse they are received into.");

    public static readonly Error GrniAccountNotSet = Error.Rule(
        "proc.grni_account_not_set", "Set Procurement:GoodsReceivedNotInvoicedAccountCode (a Liability account) before receiving or invoicing stock items.");

    public static readonly Error SupplierInvoiceNumberRequired = Error.Validation("proc.supplier_invoice_number_required", "The supplier's invoice number is required (max 50).");

    public static Error LineInvalid(int lineNo) => Error.Validation(
        "proc.line_invalid", $"Line {lineNo}: give an item code or an expense account (not both), a description (max 200), quantity above 0 (4 decimals) and unit price 0 or more (6 decimals).");

    public static Error SupplierNotFound(string code) => Error.NotFound("proc.supplier_not_found", $"Supplier {code} was not found.");

    public static Error SupplierInactive(string code) => Error.Rule("proc.supplier_inactive", $"Supplier {code} is inactive.");

    public static Error ItemNotFound(string code) => Error.NotFound("proc.item_not_found", $"Item {code} was not found in inventory.");

    public static Error ItemInactive(string code) => Error.Rule("proc.item_inactive", $"Item {code} is inactive.");

    public static Error WarehouseNotFound(string code) => Error.NotFound("proc.warehouse_not_found", $"Warehouse {code} was not found or is inactive.");

    public static Error OrderNotFound(Guid id) => Error.NotFound("proc.order_not_found", $"Purchase order {id} was not found.");

    public static Error OrderNotOpen(string number) => Error.Rule("proc.order_not_open", $"Purchase order {number} is not approved and open.");

    public static Error OrderHasReceipts(string number) => Error.Rule("proc.order_has_receipts", $"Purchase order {number} has receipts: close it instead of cancelling.");

    public static Error OrderLineNotFound(string number, int lineNo) => Error.Validation("proc.order_line_not_found", $"Purchase order {number} has no line {lineNo}.");

    public static Error OverReceipt(string number, int lineNo, decimal open) =>
        Error.Rule("proc.over_receipt", $"{number} line {lineNo}: only {open:0.####} still to receive.");

    public static Error OverInvoice(string number, int lineNo, decimal open) =>
        Error.Rule("proc.over_invoice", $"{number} line {lineNo}: only {open:0.####} received and not yet invoiced (3-way match).");

    public static Error PriceMismatch(string number, int lineNo, decimal ordered) =>
        Error.Rule("proc.price_mismatch", $"{number} line {lineNo}: invoice price must equal the order price {ordered}.");

    public static Error ReceiptOpen(string number) => Error.Conflict("proc.receipt_open", $"Purchase order {number} already has a goods receipt waiting; finish it first.");

    public static Error ReceiptNotFound(Guid id) => Error.NotFound("proc.receipt_not_found", $"Goods receipt {id} was not found.");

    public static readonly Error ReturnReasonRequired = Error.Validation("proc.return_reason_required", "Say why it goes back (max 200).");

    public static readonly Error ReturnTooEarly = Error.Validation("proc.return_too_early", "The return cannot be dated before its goods receipt or invoice.");

    public static Error NotReceived(string number) => Error.Rule("proc.not_received", $"{number} is not posted, so nothing of it can go back.");

    public static Error OverReturn(string number, int lineNo, decimal open) =>
        Error.Rule("proc.over_return", $"{number} line {lineNo}: only {open:0.####} received and not returned yet.");

    public static Error ReturnNeedsInvoice(string number, int lineNo, decimal open) =>
        Error.Rule("proc.return_needs_invoice", $"{number} line {lineNo}: only {open:0.####} is not invoiced yet. For what was invoiced, choose the supplier invoice.");

    public static Error OverCredit(string number, int lineNo, decimal open) =>
        Error.Rule("proc.over_debit", $"{number} line {lineNo}: only {open:0.####} invoiced and not returned yet.");

    public static Error ReturnOpen(string number) => Error.Conflict("proc.return_open", $"Purchase order {number} already has a return waiting; finish it first.");

    public static Error ReturnNotFound(Guid id) => Error.NotFound("proc.return_not_found", $"Return {id} was not found.");

    public static Error BillNotPosted(string number) => Error.Rule("proc.bill_not_posted", $"Bill {number} is not approved yet, so nothing can be taken off it.");

    public static Error ReturnPostingFailed(string number, string reason) =>
        Error.Rule("proc.return_posting_failed", $"{number} is approved but could not be booked: {reason} Fix the cause, then post again.");

    public static Error LandedCostNotFound(Guid id) => Error.NotFound("proc.landed_cost_not_found", $"Landed cost {id} was not found.");

    public static readonly Error LandedCostReceiptsInvalid = Error.Validation("proc.landed_cost_receipts", "Choose 1 to 20 goods receipts, each once.");

    public static readonly Error LandedCostOneWarehouse = Error.Rule("proc.landed_cost_one_warehouse", "Choose goods receipts into the same warehouse; share the costs of others apart.");

    public static readonly Error LandedCostOneShipment = Error.Rule("proc.landed_cost_one_shipment", "Choose goods receipts of one shipment; enter the costs of others apart.");

    public static Error ShipmentNotFound(Guid id) => Error.NotFound("proc.shipment_not_found", $"Shipment {id} was not found.");

    public static readonly Error ShipmentOrdersInvalid = Error.Validation("proc.shipment_orders", "Choose 1 to 20 purchase orders, each once.");

    public static Error ShipmentOrderReceived(string order) => Error.Rule("proc.shipment_order_received", $"Goods of {order} were received from this shipment, so it stays on it.");

    public static Error OrderNotOnShipment(string order, string shipment) => Error.Rule("proc.order_not_on_shipment", $"{order} is not on shipment {shipment}.");

    public static readonly Error ShipmentTextTooLong = Error.Validation("proc.shipment_text", "A text is too long: names up to 100, numbers up to 50, containers up to 200 and notes up to 500 characters.");

    public static readonly Error ShipmentDatesInvalid =
        Error.Validation("proc.shipment_dates", "Goods cannot arrive or be cleared before they left, and the free days cannot end before they arrive.");

    public static readonly Error ShipmentPapersInvalid = Error.Validation("proc.shipment_papers", "Enter up to 50 papers, each with a name (max 100) and maybe a number (max 50).");

    public static Error ShipmentClosed(string number) => Error.Conflict("proc.shipment_closed", $"Shipment {number} is closed. Open it again first.");

    public static Error ShipmentNotClosed(string number) => Error.Conflict("proc.shipment_not_closed", $"Shipment {number} is not closed.");

    public static Error ShipmentChanged(string number, string by) => Error.Conflict("proc.shipment_changed", $"{by} changed {number} while you had it open. Load it again, then make your change.");

    public static Error ShipmentUnfinished(string number, string waiting) => Error.Rule("proc.shipment_unfinished", $"{waiting} of {number} is not finished yet: approve or reject it first.");

    public static readonly Error LandedCostTooEarly = Error.Validation("proc.landed_cost_too_early", "The date cannot be before the goods were received.");

    public static Error NothingInStockOf(string number) => Error.Rule("proc.nothing_in_stock_of", $"{number} brought nothing into stock that costs can be added to.");

    public static readonly Error CostsRequired = Error.Validation("proc.costs_required", "Enter 1 to 50 costs.");

    public static Error CostInvalid(int lineNo) =>
        Error.Validation("proc.cost_invalid", $"Cost {lineNo}: needs a description (max 200) and an amount above 0 with no more decimals than the currency has.");

    public static Error CostItemNotReceived(int lineNo, string item) => Error.Rule("proc.cost_item_not_received", $"Cost {lineNo}: {item} is not on these goods receipts.");

    public static Error WeightMissing(string item) => Error.Rule("proc.weight_missing", $"{item} has no weight yet. Enter it on the item, or share by value or quantity.");

    public static Error NoValueToShareBy(int lineNo) => Error.Rule("proc.no_value_to_share_by", $"Cost {lineNo}: these goods were free, so share it by quantity or weight.");

    public static Error InvoiceNotFound(Guid id) => Error.NotFound("proc.invoice_not_found", $"Supplier invoice {id} was not found.");

    public static Error BillDuplicate(string supplier, string number) =>
        Error.Conflict("proc.bill_duplicate", $"Supplier {supplier} invoice {number} is already booked.");

    public static Error NotPostable(string number) => Error.Conflict("proc.not_postable", $"{number} is not approved or is already posted.");

    public static Error PostingFailed(string number, string reason) =>
        Error.Rule("proc.posting_failed", $"{number} is approved but inventory refused it: {reason} Fix the cause, then post again.");

    public static Error AccountNotFound(string code) => Error.Rule("proc.account_not_found", $"GL account {code} was not found.");

    public static Error AccountInactive(string code) => Error.Rule("proc.account_inactive", $"GL account {code} is inactive.");

    public static Error AccountWrongType(string code, string wanted) => Error.Rule("proc.account_wrong_type", $"GL account {code} must be {wanted}.");
}
