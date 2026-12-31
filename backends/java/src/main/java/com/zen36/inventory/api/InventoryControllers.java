package com.zen36.inventory.api;


import com.zen36.infrastructure.api.RowImport;
import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.inventory.application.InventoryDtos.*;
import com.zen36.inventory.application.InventorySetupService;
import com.zen36.inventory.application.OfferDtos.OfferDto;
import com.zen36.inventory.application.OfferDtos.SaveOfferRequest;
import com.zen36.inventory.application.OfferService;
import com.zen36.inventory.application.StockQueries;
import com.zen36.inventory.application.StockService;
import com.zen36.inventory.domain.InvErrors;
import com.zen36.inventory.domain.StockDocumentKind;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The inv routes of the contract, the same as the controllers of Zen36.Modules.Inventory. */
public final class InventoryControllers {

    private InventoryControllers() { }

    @RestController
    @RequestMapping("/api/v1/inv/warehouses")
    public static class Warehouses {

        private final InventorySetupService setup;

        public Warehouses(InventorySetupService setup) { this.setup = setup; }

        @GetMapping
        @RequirePermission("inv.stock.view")
        public List<WarehouseDto> list() { return setup.warehouses(); }

        @GetMapping("/{code}")
        @RequirePermission("inv.stock.view")
        public WarehouseDto get(@PathVariable String code) { return setup.getWarehouse(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("inv.setup.edit")
        public WarehouseDto create(@Valid @RequestBody CreateWarehouseRequest request) { return setup.createWarehouse(request); }

        @PutMapping("/{code}")
        @RequirePermission("inv.setup.edit")
        public WarehouseDto update(@PathVariable String code, @Valid @RequestBody UpdateWarehouseRequest request) { return setup.updateWarehouse(code, request); }
    }

    @RestController
    @RequestMapping("/api/v1/inv/item-groups")
    public static class ItemGroups {

        private final InventorySetupService setup;

        public ItemGroups(InventorySetupService setup) { this.setup = setup; }

        @GetMapping
        @RequirePermission("inv.stock.view")
        public List<ItemGroupDto> list() { return setup.groups(); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("inv.setup.edit")
        public ItemGroupDto create(@Valid @RequestBody CreateItemGroupRequest request) { return setup.createGroup(request); }

        @PutMapping("/{code}")
        @RequirePermission("inv.setup.edit")
        public ItemGroupDto update(@PathVariable String code, @Valid @RequestBody UpdateItemGroupRequest request) { return setup.updateGroup(code, request); }
    }

    /** Offers to customers, for a time. */
    @RestController
    @RequestMapping("/api/v1/inv/offers")
    public static class OfferList {

        private final OfferService offers;

        public OfferList(OfferService offers) { this.offers = offers; }

        @GetMapping
        @RequirePermission("inv.stock.view")
        public List<OfferDto> list() { return offers.list(); }

        @GetMapping("/{id}")
        @RequirePermission("inv.stock.view")
        public OfferDto get(@PathVariable UUID id) { return offers.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("inv.setup.edit")
        public OfferDto create(@Valid @RequestBody SaveOfferRequest request) { return offers.create(request); }

        /** It waits for approval again, and does not run until then. */
        @PutMapping("/{id}")
        @RequirePermission("inv.setup.edit")
        public OfferDto correct(@PathVariable UUID id, @Valid @RequestBody SaveOfferRequest request) { return offers.correct(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("inv.documents.approve")
        public OfferDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return offers.approve(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("inv.documents.approve")
        public OfferDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return offers.reject(id, request); }

        @PostMapping("/{id}/stop")
        @RequirePermission("inv.setup.edit")
        public OfferDto stop(@PathVariable UUID id) { return offers.stop(id); }
    }

    @RestController
    @RequestMapping("/api/v1/inv/items")
    public static class Items {

        private final InventorySetupService setup;
        private final StockQueries stock;
        private final RowImport rowImport;

        public Items(InventorySetupService setup, StockQueries stock, RowImport rowImport) {
            this.setup = setup;
            this.stock = stock;
            this.rowImport = rowImport;
        }

        @GetMapping
        @RequirePermission("inv.stock.view")
        public List<ItemDto> list(@RequestParam(defaultValue = "false") boolean includeInactive) { return setup.items(includeInactive); }

        @GetMapping("/{code}")
        @RequirePermission("inv.stock.view")
        public ItemDto get(@PathVariable String code) { return setup.getItem(code); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("inv.setup.edit")
        public ItemDto create(@Valid @RequestBody CreateItemRequest request) { return setup.createItem(request); }

        @PostMapping("/import")
        @RequirePermission("inv.setup.edit")
        public RowImport.Result importRows(@Valid @RequestBody RowImport.Request<CreateItemRequest> request) { return rowImport.run(request, setup::createItem); }

        @PutMapping("/{code}")
        @RequirePermission("inv.setup.edit")
        public ItemDto update(@PathVariable String code, @Valid @RequestBody UpdateItemRequest request) { return setup.updateItem(code, request); }

        /** Group, price, tax, barcodes and packs; replaces what was there. */
        @PutMapping("/{code}/selling")
        @RequirePermission("inv.setup.edit")
        public ItemDto setSelling(@PathVariable String code, @Valid @RequestBody ItemSellingRequest request) { return setup.setSelling(code, request); }

        /** Stock card: every movement of the item, with the balance after each. */
        @GetMapping("/{code}/moves")
        @RequirePermission("inv.stock.view")
        public List<StockMoveDto> moves(@PathVariable String code, @RequestParam(required = false) String warehouseCode, @RequestParam(required = false) LocalDate start,
                                        @RequestParam(required = false) LocalDate end) { return stock.moves(code, warehouseCode, start, end); }
    }

    @RestController
    @RequestMapping("/api/v1/inv/stock-documents")
    public static class StockDocuments {

        private final StockService stock;

        public StockDocuments(StockService stock) { this.stock = stock; }

        @GetMapping
        @RequirePermission("inv.stock.view")
        public List<StockDocumentDto> list(@RequestParam(required = false) StockDocumentKind kind) { return stock.list(kind); }

        @GetMapping("/{id}")
        @RequirePermission("inv.stock.view")
        public StockDocumentDto get(@PathVariable UUID id) { return stock.get(id); }

        /** Any of these gets in; the service asks for the one that goes with the kind. */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission({"inv.receipts.edit", "inv.issues.edit", "inv.transfers.edit", "inv.counts.edit"})
        public StockDocumentDto create(@Valid @RequestBody CreateStockDocumentRequest request) { return stock.create(request); }

        /** Corrects a document that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
        @PutMapping("/{id}")
        @RequirePermission({"inv.receipts.edit", "inv.issues.edit", "inv.transfers.edit", "inv.counts.edit"})
        public StockDocumentDto correct(@PathVariable UUID id, @Valid @RequestBody CreateStockDocumentRequest request) { return stock.correct(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("inv.documents.approve")
        public StockDocumentDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return stock.approve(id, decision); }

        @PostMapping("/{id}/reject")
        @RequirePermission("inv.documents.approve")
        public StockDocumentDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest decision) { return stock.reject(id, decision); }

        /** Again, after the ledger refused it. The new refusal is saved by now; the caller still has to hear about it. */
        @PostMapping("/{id}/post")
        @RequirePermission("inv.documents.approve")
        public StockDocumentDto post(@PathVariable UUID id) {
            var document = stock.post(id);
            if (document.postingError() != null) {
                throw InvErrors.postingFailed(document.number(), document.postingError()).toException();
            }
            return document;
        }
    }

    /** Goods on the way between warehouses, and their arrival. An arrival is a stock document: it is read, approved and rejected as one. */
    @RestController
    @RequestMapping("/api/v1/inv")
    public static class Arrivals {

        private final StockService stock;

        public Arrivals(StockService stock) { this.stock = stock; }

        @GetMapping("/on-the-way")
        @RequirePermission("inv.stock.view")
        public List<OnTheWayDto> list() { return stock.onTheWay(); }

        @GetMapping("/on-the-way/{transferId}")
        @RequirePermission("inv.stock.view")
        public OnTheWayDto get(@PathVariable UUID transferId) { return stock.onTheWay(transferId); }

        @PostMapping("/arrivals")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("inv.receipts.edit")
        public StockDocumentDto create(@Valid @RequestBody CreateArrivalRequest request) { return stock.arrive(request); }
    }

    @RestController
    @RequestMapping("/api/v1/inv")
    public static class StockReports {

        private final InventorySetupService setup;
        private final StockQueries stock;

        public StockReports(InventorySetupService setup, StockQueries stock) {
            this.setup = setup;
            this.stock = stock;
        }

        /** Accounts to choose from for items, receipts and issues. */
        @GetMapping("/accounts")
        @RequirePermission("inv.stock.view")
        public List<StockAccountDto> accounts() { return setup.accounts(); }

        /** Tax codes an item can be sold with. */
        @GetMapping("/tax-codes")
        @RequirePermission("inv.stock.view")
        public List<ItemTaxCodeDto> taxCodes() { return setup.taxCodes(); }

        /** On hand, value and average cost per item per warehouse (stock valuation). */
        @GetMapping("/balances")
        @RequirePermission("inv.stock.view")
        public List<StockBalanceDto> balances(@RequestParam(required = false) String itemCode, @RequestParam(required = false) String warehouseCode,
                                              @RequestParam(defaultValue = "false") boolean includeZero) { return stock.balancesAndReserved(itemCode, warehouseCode, includeZero); }

        /** Batches on hand per warehouse, those that expire first at the top. */
        @GetMapping("/batches")
        @RequirePermission("inv.stock.view")
        public List<BatchOnHandDto> batches(@RequestParam(required = false) String itemCode, @RequestParam(required = false) String warehouseCode,
                                            @RequestParam(required = false) Integer expiringInDays, @RequestParam(defaultValue = "false") boolean includeZero) {
            return stock.batches(itemCode, warehouseCode, expiringInDays, includeZero);
        }

        /** Where a batch came from and where it went, for a recall. */
        @GetMapping("/batch-moves")
        @RequirePermission("inv.stock.view")
        public List<BatchMoveDto> batchMoves(@RequestParam String itemCode, @RequestParam String batch) { return stock.batchMoves(itemCode, batch); }

        /** Active items at or below their reorder level (all warehouses together). */
        @GetMapping("/reorder")
        @RequirePermission("inv.stock.view")
        public List<ReorderRowDto> reorder() { return stock.reorder(); }
    }
}
