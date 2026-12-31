using Zen36.SharedKernel;

namespace Zen36.Modules.Inventory.Domain;

public static class InvErrors
{
    public static readonly Error CodeInvalid = Error.Validation("inv.code_invalid", "Code: letters, digits, '.', '_' or '-', max 30.");

    public static readonly Error NameRequired = Error.Validation("inv.name_required", "Name is required (max 200).");

    public static readonly Error UnitRequired = Error.Validation("inv.unit_required", "Unit of measure is required (max 20), e.g. pcs, kg, litre.");

    public static readonly Error AccountsRequired = Error.Validation("inv.accounts_required", "Inventory and adjustment accounts are required (max 20).");

    public static readonly Error ReorderLevelInvalid = Error.Validation("inv.reorder_level_invalid", "Reorder level must be 0 or more.");

    public static readonly Error WeightInvalid = Error.Validation("inv.weight_invalid", "Weight: more than 0 kg, at most 6 decimals.");

    public static readonly Error CostChangeInvalid = Error.Validation("inv.cost_change_invalid", "Costs are added to stock by a landed cost in Procurement, not here.");

    public static readonly Error PriceInvalid = Error.Validation("inv.price_invalid", "Price: more than 0, at most 2 decimals.");

    public static readonly Error PackInvalid = Error.Validation(
        "inv.pack_invalid", "Packs: at most 10, each with its own name (max 20, not the unit's) and a quantity above 0 with at most 3 decimals.");

    public static readonly Error BarcodeInvalid = Error.Validation("inv.barcode_invalid", "Barcodes: at most 20 per item, each once, 1 to 50 characters without spaces.");

    public static Error BarcodeTaken(string code, string item) => Error.Conflict("inv.barcode_taken", $"'{code}' already belongs to item {item}.");

    public static Error GroupNotFound(string code) => Error.NotFound("inv.group_not_found", $"Item group {code} was not found or is not in use.");

    public static Error GroupExists(string code) => Error.Conflict("inv.group_exists", $"Item group {code} already exists.");

    public static readonly Error OfferNameInvalid = Error.Validation("inv.offer_name_invalid", "An offer needs a name of at most 60 characters: customers read it on the receipt.");

    public static readonly Error OfferValueInvalid = Error.Validation(
        "inv.offer_value_invalid", "Give the value (above 0, at most 2 decimals, a percentage at most 100) and the quantities (whole, 1 to 1000; a set for one price has 2 or more).");

    public static readonly Error OfferTimeInvalid = Error.Validation("inv.offer_time_invalid", "The last day cannot be before the first, and the hours must end after they begin.");

    public static readonly Error OfferTooWide = Error.Validation("inv.offer_too_wide", "An offer names at most 500 items and groups; use a group, or everything.");

    public static Error OfferNotFound(Guid id) => Error.NotFound("inv.offer_not_found", $"Offer {id} was not found.");

    public static Error OfferStopped(string code) => Error.Rule("inv.offer_stopped", $"Offer {code} was stopped. Make a new one.");

    public static Error OfferNotRunning(string code) => Error.Rule("inv.offer_not_running", $"Offer {code} is not approved or was stopped already.");

    public static Error TaxCodeUnusable(string code) => Error.Rule("inv.tax_code_unusable", $"Tax code {code} does not exist, is not approved or has no account for sales.");

    public static readonly Error LinesRequired = Error.Validation("inv.lines_required", "A stock document needs at least one line, at most 500, each item at most once.");

    public static readonly Error QuantityInvalid = Error.Validation(
        "inv.quantity_invalid", "Quantity must be above 0 (a count may be 0), with at most 4 decimals.");

    public static readonly Error UnitCostInvalid = Error.Validation("inv.unit_cost_invalid", "Unit cost must be 0 or more, with at most 6 decimals.");

    public static readonly Error ContraAccountRequired = Error.Validation(
        "inv.contra_account_required", "Receipts need the account credited (payables clearing, bank, opening balances); issues need the account debited (expense, WIP).");

    public static readonly Error TransferWarehousesInvalid = Error.Validation("inv.transfer_warehouses_invalid", "A transfer needs a different destination warehouse.");

    public static readonly Error ToWarehouseNotAllowed = Error.Validation("inv.to_warehouse_not_allowed", "Only transfers have a destination warehouse.");

    public static readonly Error ReferenceTooLong = Error.Validation("inv.reference_too_long", "Reference max 50, notes max 500.");

    public static readonly Error SourceInvalid = Error.Validation("inv.source_invalid", "Source key (max 100) and approver are required.");

    public static Error SourceRace(string key) => Error.Conflict("inv.source_race", $"Stock for {key} is being received by another request; try again.");

    public static Error ItemNotFound(string code) => Error.NotFound("inv.item_not_found", $"Item {code} was not found.");

    public static Error ItemIdNotFound(Guid id) => Error.NotFound("inv.item_not_found", $"Item {id} was not found.");

    public static Error ItemExists(string code) => Error.Conflict("inv.item_exists", $"Item {code} already exists.");

    public static Error ItemInactive(string code) => Error.Rule("inv.item_inactive", $"Item {code} is inactive.");

    public static Error ItemHasStock(string code) => Error.Rule("inv.item_has_stock", $"Item {code} has stock: its accounts and the keeping of batches cannot change, and it cannot be deactivated.");

    public static Error WarehouseNotFound(string code) => Error.NotFound("inv.warehouse_not_found", $"Warehouse {code} was not found.");

    public static Error WarehouseExists(string code) => Error.Conflict("inv.warehouse_exists", $"Warehouse {code} already exists.");

    public static Error WarehouseInactive(string code) => Error.Rule("inv.warehouse_inactive", $"Warehouse {code} is inactive.");

    public static Error WarehouseHasStock(string code) => Error.Rule("inv.warehouse_has_stock", $"Warehouse {code} has stock and cannot be deactivated.");

    public static Error WarehouseIsTransit(string code) =>
        Error.Rule("inv.warehouse_is_transit", $"{code} holds goods on the way between warehouses: it cannot be chosen or deactivated.");

    public static readonly Error TravelsInvalid = Error.Validation("inv.travels_invalid", "Only a transfer can travel and be received on arrival.");

    public static Error NotTravelling(string number) => Error.Rule("inv.not_travelling", $"{number} has no goods on the way.");

    public static Error ArrivalWarehouse(string from, string to) => Error.Rule("inv.arrival_warehouse", $"These goods arrive in {to}, or go back to {from}.");

    public static Error ArrivalTooEarly(string number, DateOnly sent) => Error.Rule("inv.arrival_too_early", $"{number} left on {sent:yyyy-MM-dd}: its goods cannot arrive before that.");

    public static readonly Error ArrivalInvalid = Error.Validation(
        "inv.arrival_invalid", "Give each item once with what came in, what is missing or both: 0 or more, with at most 4 decimals. Batches add up to their item.");

    public static Error ArrivalTooMuch(string item, decimal left) =>
        Error.Rule("inv.arrival_too_much", $"Item {item}: only {left:0.####} is still on the way. Enter what is over with a stock count.");

    public static Error DocumentNotFound(Guid id) => Error.NotFound("inv.document_not_found", $"Stock document {id} was not found.");

    public static Error UnitCostRequired(string item) => Error.Validation("inv.unit_cost_required", $"Item {item}: receipts need a unit cost.");

    public static Error UnitCostNotAllowed(string item) => Error.Validation("inv.unit_cost_not_allowed", $"Item {item}: only receipts and counts take a unit cost.");

    public static Error InsufficientStock(string item, string warehouse, decimal onHand, decimal wanted) =>
        Error.Rule("inv.insufficient_stock", $"Item {item} in {warehouse}: {onHand} on hand, {wanted} needed. Negative stock is not allowed.");

    public static Error CountCostUnknown(string item, string warehouse) =>
        Error.Rule("inv.count_cost_unknown", $"Item {item} in {warehouse} has no stock to take a cost from: give the counted line a unit cost.");

    public static Error BackDated(string item, string warehouse, DateOnly last) =>
        Error.Rule("inv.back_dated", $"Item {item} in {warehouse} already has movements up to {last:yyyy-MM-dd}: stock posts in date order.");

    public static Error BatchNotFound(string item, string batch) => Error.NotFound("inv.batch_not_found", $"Item {item} has no batch {batch}.");

    public static Error BatchesRequired(string item) => Error.Validation("inv.batches_required", $"Item {item} is kept in batches: give the batch numbers.");

    public static Error BatchesNotAllowed(string item) => Error.Validation("inv.batches_not_allowed", $"Item {item} is not kept in batches.");

    public static Error BatchesInvalid(string item) =>
        Error.Validation("inv.batches_invalid", $"Item {item}: each batch once, with a number of at most 50 characters and a quantity; together they must be the quantity of the line.");

    public static Error BatchAlreadyExpired(string item, string batch, DateOnly expiry) =>
        Error.Rule("inv.batch_already_expired", $"Item {item} batch {batch} expired on {expiry:yyyy-MM-dd}: it cannot be received.");

    public static Error BatchExpiryDiffers(string item, string batch, DateOnly? expiry) =>
        Error.Rule("inv.batch_expiry_differs", $"Item {item} batch {batch} is known with {(expiry is { } e ? $"expiry date {e:yyyy-MM-dd}" : "no expiry date")}. One batch has one expiry date.");

    public static Error BatchShort(string item, string batch, string warehouse, decimal onHand, decimal wanted) =>
        Error.Rule("inv.batch_short", $"Item {item} batch {batch} in {warehouse}: {onHand:0.####} on hand, {wanted:0.####} needed.");

    public static Error BatchesGone(string item, string warehouse) =>
        Error.Rule("inv.batches_gone", $"Item {item} in {warehouse}: not enough is left of the batches that came in with this receipt.");

    public static Error RestExpired(string item, string warehouse, decimal inDate, decimal wanted) =>
        Error.Rule("inv.rest_expired", $"Item {item} in {warehouse}: {inDate:0.####} not expired, {wanted:0.####} needed. The rest has expired.");

    public static Error KindFixed(string number) =>
        Error.Rule("inv.kind_fixed", $"{number} cannot become another kind of document. Reject it and enter a new one.");

    public static Error NotPostable(string number) => Error.Conflict("inv.not_postable", $"{number} is not approved or is already posted.");

    public static Error PostingFailed(string number, string reason) =>
        Error.Rule("inv.posting_failed", $"{number} is approved but the ledger refused it: {reason} Fix the cause, then post again.");

    public static Error AccountNotFound(string code) => Error.Rule("inv.account_not_found", $"GL account {code} was not found.");

    public static Error AccountInactive(string code) => Error.Rule("inv.account_inactive", $"GL account {code} is inactive.");

    public static Error AccountWrongType(string code, string wanted) => Error.Rule("inv.account_wrong_type", $"GL account {code} must be {wanted}.");
}
