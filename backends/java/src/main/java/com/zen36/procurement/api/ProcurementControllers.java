package com.zen36.procurement.api;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.procurement.application.ProcurementDtos.*;
import com.zen36.procurement.application.LandedCostService;
import com.zen36.procurement.application.PurchaseChoicesService;
import com.zen36.procurement.application.PurchaseReturnService;
import com.zen36.procurement.application.PurchasingService;
import com.zen36.procurement.application.ShipmentService;
import com.zen36.procurement.domain.OrderState;
import com.zen36.procurement.domain.ProcErrors;
import jakarta.validation.Valid;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The 37 proc routes of the contract, the same as the controllers of Zen36.Modules.Procurement. */
public final class ProcurementControllers {

    private ProcurementControllers() { }

    @RestController
    @RequestMapping("/api/v1/proc/purchase-orders")
    public static class PurchaseOrders {

        private final PurchasingService purchasing;

        public PurchaseOrders(PurchasingService purchasing) { this.purchasing = purchasing; }

        @GetMapping
        @RequirePermission("proc.orders.view")
        public List<PurchaseOrderDto> list(@RequestParam(required = false) String supplierCode, @RequestParam(required = false) OrderState state) {
            return purchasing.listOrders(supplierCode, state);
        }

        @GetMapping("/{id}")
        @RequirePermission("proc.orders.view")
        public PurchaseOrderDto get(@PathVariable UUID id) { return purchasing.getOrder(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("proc.orders.edit")
        public PurchaseOrderDto create(@Valid @RequestBody CreatePurchaseOrderRequest request) { return purchasing.createOrder(request); }

        /** Corrects an order that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
        @PutMapping("/{id}")
        @RequirePermission("proc.orders.edit")
        public PurchaseOrderDto correct(@PathVariable UUID id, @Valid @RequestBody CreatePurchaseOrderRequest request) { return purchasing.correctOrder(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("proc.orders.approve")
        public PurchaseOrderDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return purchasing.approveOrder(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("proc.orders.approve")
        public PurchaseOrderDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return purchasing.rejectOrder(id, request); }

        /** Short-close: nothing more is expected on this order. */
        @PostMapping("/{id}/close")
        @RequirePermission("proc.orders.edit")
        public PurchaseOrderDto close(@PathVariable UUID id) { return purchasing.closeOrder(id); }

        /** Cancel an approved order that has no receipts. */
        @PostMapping("/{id}/cancel")
        @RequirePermission("proc.orders.edit")
        public PurchaseOrderDto cancel(@PathVariable UUID id) { return purchasing.cancelOrder(id); }
    }

    @RestController
    @RequestMapping("/api/v1/proc/goods-receipts")
    public static class GoodsReceipts {

        private final PurchasingService purchasing;

        public GoodsReceipts(PurchasingService purchasing) { this.purchasing = purchasing; }

        @GetMapping
        @RequirePermission("proc.orders.view")
        public List<GoodsReceiptDto> list(@RequestParam(required = false) UUID orderId) { return purchasing.listReceipts(orderId); }

        @GetMapping("/{id}")
        @RequirePermission("proc.orders.view")
        public GoodsReceiptDto get(@PathVariable UUID id) { return purchasing.getReceipt(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("proc.receipts.edit")
        public GoodsReceiptDto create(@Valid @RequestBody CreateGoodsReceiptRequest request) { return purchasing.createReceipt(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("proc.receipts.approve")
        public GoodsReceiptDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return purchasing.approveReceipt(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("proc.receipts.approve")
        public GoodsReceiptDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return purchasing.rejectReceipt(id, request); }

        /** Retry sending an approved receipt to inventory (after fixing why it was refused). */
        @PostMapping("/{id}/post")
        @RequirePermission("proc.receipts.approve")
        public GoodsReceiptDto post(@PathVariable UUID id) {
            var receipt = purchasing.postReceipt(id);
            if (receipt.postingError() != null) {
                throw ProcErrors.postingFailed(receipt.number(), receipt.postingError()).toException(); // saved by now; the caller still has to hear about it
            }
            return receipt;
        }
    }

    @RestController
    @RequestMapping("/api/v1/proc/supplier-invoices")
    public static class SupplierInvoices {

        private final PurchasingService purchasing;

        public SupplierInvoices(PurchasingService purchasing) { this.purchasing = purchasing; }

        @GetMapping
        @RequirePermission("proc.orders.view")
        public List<SupplierInvoiceDto> list(@RequestParam(required = false) UUID orderId) { return purchasing.listInvoices(orderId); }

        @GetMapping("/{id}")
        @RequirePermission("proc.orders.view")
        public SupplierInvoiceDto get(@PathVariable UUID id) { return purchasing.getInvoice(id); }

        /** Match a supplier invoice to the order (3-way) and book it as an AP bill (finance approves the bill). */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("proc.invoices.match")
        public SupplierInvoiceDto create(@Valid @RequestBody CreateSupplierInvoiceRequest request) { return purchasing.createInvoice(request); }
    }

    @RestController
    @RequestMapping("/api/v1/proc/returns")
    public static class PurchaseReturns {

        private final PurchaseReturnService returns;

        public PurchaseReturns(PurchaseReturnService returns) { this.returns = returns; }

        @GetMapping
        @RequirePermission("proc.orders.view")
        public List<PurchaseReturnDto> list(@RequestParam(required = false) UUID orderId) { return returns.list(orderId); }

        @GetMapping("/{id}")
        @RequirePermission("proc.orders.view")
        public PurchaseReturnDto get(@PathVariable UUID id) { return returns.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("proc.receipts.edit")
        public PurchaseReturnDto create(@Valid @RequestBody CreatePurchaseReturnRequest request) { return returns.create(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("proc.receipts.approve")
        public PurchaseReturnDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return returns.approve(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("proc.receipts.approve")
        public PurchaseReturnDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return returns.reject(id, request); }

        /** Books an approved return again (after fixing why it was refused). */
        @PostMapping("/{id}/post")
        @RequirePermission("proc.receipts.approve")
        public PurchaseReturnDto post(@PathVariable UUID id) {
            var back = returns.post(id);
            if (back.postingError() != null) {
                throw ProcErrors.returnPostingFailed(back.number(), back.postingError()).toException(); // saved by now; the caller still has to hear about it
            }
            return back;
        }
    }

    @RestController
    @RequestMapping("/api/v1/proc/landed-costs")
    public static class LandedCosts {

        private final LandedCostService landedCosts;

        public LandedCosts(LandedCostService landedCosts) { this.landedCosts = landedCosts; }

        @GetMapping
        @RequirePermission("proc.orders.view")
        public List<LandedCostDto> list() { return landedCosts.list(); }

        @GetMapping("/{id}")
        @RequirePermission("proc.orders.view")
        public LandedCostDto get(@PathVariable UUID id) { return landedCosts.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("proc.receipts.edit")
        public LandedCostDto create(@Valid @RequestBody CreateLandedCostRequest request) { return landedCosts.create(request); }

        /** What each item would cost. Saves nothing. */
        @PostMapping("/preview")
        @RequirePermission("proc.receipts.edit")
        public List<LandedCostItemDto> preview(@Valid @RequestBody CreateLandedCostRequest request) { return landedCosts.preview(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("proc.receipts.approve")
        public LandedCostDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return landedCosts.approve(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("proc.receipts.approve")
        public LandedCostDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return landedCosts.reject(id, request); }

        /** Books an approved landed cost again (after fixing why it was refused). */
        @PostMapping("/{id}/post")
        @RequirePermission("proc.receipts.approve")
        public LandedCostDto post(@PathVariable UUID id) {
            var landed = landedCosts.post(id);
            if (landed.postingError() != null) {
                throw ProcErrors.postingFailed(landed.number(), landed.postingError()).toException(); // saved by now; the caller still has to hear about it
            }
            return landed;
        }
    }

    /** The files of goods from abroad. They book nothing. */
    @RestController
    @RequestMapping("/api/v1/proc/shipments")
    public static class Shipments {

        private final ShipmentService shipments;

        public Shipments(ShipmentService shipments) { this.shipments = shipments; }

        @GetMapping
        @RequirePermission("proc.orders.view")
        public List<ShipmentSummaryDto> list() { return shipments.list(); }

        @GetMapping("/{id}")
        @RequirePermission("proc.orders.view")
        public ShipmentDto get(@PathVariable UUID id) { return shipments.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("proc.orders.edit")
        public ShipmentDto create(@Valid @RequestBody SaveShipmentRequest request) { return shipments.create(request); }

        @PutMapping("/{id}")
        @RequirePermission("proc.orders.edit")
        public ShipmentDto change(@PathVariable UUID id, @Valid @RequestBody SaveShipmentRequest request) { return shipments.change(id, request); }

        @PostMapping("/{id}/close")
        @RequirePermission("proc.orders.edit")
        public ShipmentDto close(@PathVariable UUID id) { return shipments.close(id); }

        @PostMapping("/{id}/reopen")
        @RequirePermission("proc.orders.edit")
        public ShipmentDto reopen(@PathVariable UUID id) { return shipments.reopen(id); }
    }

    @RestController
    @RequestMapping("/api/v1/proc/choices")
    public static class PurchaseChoices {

        private final PurchaseChoicesService choices;

        public PurchaseChoices(PurchaseChoicesService choices) { this.choices = choices; }

        /** What the purchase forms offer, for users who may see neither the ledger nor the inventory. */
        @GetMapping
        @RequirePermission("proc.orders.view")
        public PurchaseChoicesDto get() { return choices.get(); }
    }
}
