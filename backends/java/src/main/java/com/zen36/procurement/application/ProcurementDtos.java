package com.zen36.procurement.application;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.procurement.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). changedBy = the maker. */
public final class ProcurementDtos {

    private ProcurementDtos() { }

    /** A stock line has an item code; a service line an expense (or asset) account. Not both. */
    public record OrderLineRequest(String itemCode, String expenseAccountCode, String description, @NotNull BigDecimal quantity, @NotNull BigDecimal unitPrice, String taxCode) { }

    public record CreatePurchaseOrderRequest(@NotBlank @Size(max = 20) String supplierCode, @NotNull LocalDate orderDate, LocalDate expectedDate,
                           @Size(max = 30) String warehouseCode, @Size(max = 50) String reference, @Size(max = 500) String notes,
                           @NotEmpty @Size(max = PurchaseOrder.MAX_LINES) List<@NotNull @Valid OrderLineRequest> lines) { }

    public record PurchaseOrderLineDto(int lineNo, String itemCode, String expenseAccountCode, String description, BigDecimal quantity, BigDecimal unitPrice, String taxCode,
                           BigDecimal net, BigDecimal received, BigDecimal invoiced, BigDecimal returned) {
        static PurchaseOrderLineDto of(PurchaseOrderLine l) {
            return new PurchaseOrderLineDto(l.getLineNo(), l.getItemCode(), l.getExpenseAccountCode(), l.getDescription(), l.getQuantity(), l.getUnitPrice(), l.getTaxCode(),
                l.getNet(), l.getReceived(), l.getInvoiced(), l.getReturned());
        }
    }

    public record PurchaseOrderDto(UUID id, String number, String supplierCode, String supplierName, String currencyCode, LocalDate orderDate, LocalDate expectedDate,
                           String warehouseCode, String reference, String notes, OrderState state, BigDecimal netTotal, ApprovalStatus status, String verifiedBy,
                           OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt,
                           List<PurchaseOrderLineDto> lines) {
        static PurchaseOrderDto of(PurchaseOrder o) {
            return new PurchaseOrderDto(o.getId(), o.getNumber(), o.getSupplierCode(), o.getSupplierName(), o.getCurrencyCode(), o.getOrderDate(), o.getExpectedDate(),
                o.getWarehouseCode(), o.getReference(), o.getNotes(), o.getState(), o.getNetTotal(), o.getStatus(), o.getVerifiedBy(), o.getVerifiedAt(),
                o.getVerifierRemarks(), o.getCreatedBy(), o.getCreatedAt(), o.getMaker(), o.changedAt(), o.getLines().stream().map(PurchaseOrderLineDto::of).toList());
        }
    }

    public record ReceiptLineRequest(int lineNo, @NotNull BigDecimal quantity) { }

    /** expiryDate: last day it may be used or sold; null: it does not expire. */
    public record BatchQuantityDto(@NotNull String batch, LocalDate expiryDate, @NotNull BigDecimal quantity) { }

    /** batches: for items kept in batches, together the quantity. */
    public record GoodsReceiptLineRequest(int lineNo, @NotNull BigDecimal quantity, List<@NotNull @Valid BatchQuantityDto> batches) { }

    public record CreateGoodsReceiptRequest(@NotNull UUID orderId, @NotNull LocalDate date, @Size(max = 500) String notes,
                           @NotEmpty List<@NotNull @Valid GoodsReceiptLineRequest> lines, UUID shipmentId) { }

    public record GoodsReceiptLineDto(int orderLineNo, String itemCode, String description, BigDecimal quantity, BigDecimal unitPrice, BigDecimal unitCost,
                           List<BatchQuantityDto> batches) {
        static GoodsReceiptLineDto of(GoodsReceipt r, GoodsReceiptLine l) {
            return new GoodsReceiptLineDto(l.getOrderLineNo(), l.getItemCode(), l.getDescription(), l.getQuantity(), l.getUnitPrice(),
                r.isPosted() && l.getItemCode() != null ? r.unitCost(l) : null, l.batches().stream().map(b -> new BatchQuantityDto(b.code(), b.expiryDate(), b.quantity())).toList());
        }
    }

    public record GoodsReceiptDto(UUID id, String number, UUID orderId, String orderNumber, LocalDate date, String warehouseCode, String notes, String stockDocumentNumber,
                           OffsetDateTime postedAt, String postingError, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks,
                           String createdBy, OffsetDateTime createdAt, BigDecimal exchangeRate, LocalDate rateDate, UUID shipmentId, String shipmentNumber,
                           List<GoodsReceiptLineDto> lines) {
        static GoodsReceiptDto of(GoodsReceipt r) {
            return new GoodsReceiptDto(r.getId(), r.getNumber(), r.getOrderId(), r.getOrderNumber(), r.getDate(), r.getWarehouseCode(), r.getNotes(),
                r.getStockDocumentNumber(), r.getPostedAt(), r.getPostingError(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(),
                r.getCreatedBy(), r.getCreatedAt(), r.getExchangeRate(), r.getRateDate(), r.getShipmentId(), r.getShipmentNumber(),
                r.getLines().stream().map(l -> GoodsReceiptLineDto.of(r, l)).toList());
        }
    }

    public record InvoiceLineRequest(int lineNo, @NotNull BigDecimal quantity, @NotNull BigDecimal unitPrice) { }

    public record CreateSupplierInvoiceRequest(@NotNull UUID orderId, @NotBlank @Size(max = 50) String supplierInvoiceNumber, @NotNull LocalDate invoiceDate,
                           @NotEmpty List<@NotNull @Valid InvoiceLineRequest> lines) { }

    public record SupplierInvoiceLineDto(int orderLineNo, BigDecimal quantity, BigDecimal unitPrice) {
        static SupplierInvoiceLineDto of(SupplierInvoiceLine l) {
            return new SupplierInvoiceLineDto(l.getOrderLineNo(), l.getQuantity(), l.getUnitPrice());
        }
    }

    public record SupplierInvoiceDto(UUID id, String number, UUID orderId, String orderNumber, String supplierCode, String supplierInvoiceNumber, LocalDate invoiceDate,
                           UUID billId, String billNumber, BigDecimal grossTotal, String createdBy, OffsetDateTime createdAt, List<SupplierInvoiceLineDto> lines) {
        static SupplierInvoiceDto of(SupplierInvoice i) {
            return new SupplierInvoiceDto(i.getId(), i.getNumber(), i.getOrderId(), i.getOrderNumber(), i.getSupplierCode(), i.getSupplierInvoiceNumber(), i.getInvoiceDate(),
                i.getBillId(), i.getBillNumber(), i.getGrossTotal(), i.getCreatedBy(), i.getCreatedAt(), i.getLines().stream().map(SupplierInvoiceLineDto::of).toList());
        }
    }

    /** invoiceId: The supplier invoice to debit; null when it was not invoiced yet. */
    public record CreatePurchaseReturnRequest(@NotNull UUID receiptId, UUID invoiceId, @NotNull LocalDate date, @NotBlank @Size(max = 200) String reason,
                           @NotEmpty List<@NotNull @Valid ReceiptLineRequest> lines) { }

    public record PurchaseReturnLineDto(int orderLineNo, String itemCode, String description, BigDecimal quantity, BigDecimal unitPrice) {
        static PurchaseReturnLineDto of(PurchaseReturnLine l) {
            return new PurchaseReturnLineDto(l.getOrderLineNo(), l.getItemCode(), l.getDescription(), l.getQuantity(), l.getUnitPrice());
        }
    }

    public record PurchaseReturnDto(UUID id, String number, UUID orderId, String orderNumber, String supplierCode, UUID receiptId, String receiptNumber, UUID invoiceId,
                           String invoiceNumber, LocalDate date, String reason, UUID debitNoteId, String debitNoteNumber, String stockDocumentNumber, OffsetDateTime postedAt,
                           String postingError, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String createdBy,
                           OffsetDateTime createdAt, List<PurchaseReturnLineDto> lines) {
        static PurchaseReturnDto of(PurchaseReturn r) {
            return new PurchaseReturnDto(r.getId(), r.getNumber(), r.getOrderId(), r.getOrderNumber(), r.getSupplierCode(), r.getReceiptId(), r.getReceiptNumber(),
                r.getInvoiceId(), r.getInvoiceNumber(), r.getDate(), r.getReason(), r.getDebitNoteId(), r.getDebitNoteNumber(), r.getStockDocumentNumber(), r.getPostedAt(),
                r.getPostingError(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(), r.getCreatedBy(), r.getCreatedAt(),
                r.getLines().stream().map(PurchaseReturnLineDto::of).toList());
        }
    }

    /** amount: base currency, without tax that is claimed back. itemCode: only for this item; null: shared over all. */
    public record LandedCostLineDto(String description, @NotNull BigDecimal amount, @NotNull CostBasis basis, String itemCode) { }

    public record CreateLandedCostRequest(@NotEmpty @Size(max = LandedCost.MAX_RECEIPTS) List<@NotNull UUID> receiptIds, @NotNull LocalDate date, String reference, String notes,
                           @NotEmpty @Size(max = LandedCost.MAX_COSTS) List<@NotNull @Valid LandedCostLineDto> costs) { }

    public record LandedCostReceiptDto(UUID receiptId, String receiptNumber, String orderNumber) { }

    /** weight: of the whole quantity, in kg. share: its part of the costs. */
    public record LandedCostItemDto(String itemCode, String description, BigDecimal quantity, BigDecimal value, BigDecimal weight, BigDecimal share, BigDecimal unitCost,
                           BigDecimal landedUnitCost) {
        static LandedCostItemDto of(LandedCostItem i) {
            return of(new LandedCost.LandedGoods(i.getItemCode(), i.getDescription(), i.getQuantity(), i.getValue(), i.getUnitWeight()), i.getShare());
        }

        static LandedCostItemDto of(LandedCost.LandedGoods g, BigDecimal share) {
            return new LandedCostItemDto(g.itemCode(), g.description(), g.quantity(), g.value(), g.unitWeight() == null ? null : g.quantity().multiply(g.unitWeight()), share,
                g.value().divide(g.quantity(), 4, RoundingMode.HALF_UP), g.value().add(share).divide(g.quantity(), 4, RoundingMode.HALF_UP));
        }
    }

    /** inStock: added to the value of the stock; the rest was for goods that are gone. */
    public record LandedCostDto(UUID id, String number, LocalDate date, String reference, String notes, String warehouseCode, BigDecimal total, BigDecimal inStock, String stockDocumentNumber,
                           OffsetDateTime postedAt, String postingError, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks,
                           String createdBy, OffsetDateTime createdAt, List<LandedCostReceiptDto> receipts, List<LandedCostLineDto> costs, List<LandedCostItemDto> items) {
        static LandedCostDto of(LandedCost c) {
            return new LandedCostDto(c.getId(), c.getNumber(), c.getDate(), c.getReference(), c.getNotes(), c.getWarehouseCode(), c.getTotal(), c.getInStock(), c.getStockDocumentNumber(),
                c.getPostedAt(), c.getPostingError(), c.getStatus(), c.getVerifiedBy(), c.getVerifiedAt(), c.getVerifierRemarks(), c.getCreatedBy(), c.getCreatedAt(),
                c.getReceipts().stream().map(r -> new LandedCostReceiptDto(r.getReceiptId(), r.getReceiptNumber(), r.getOrderNumber())).toList(),
                c.getCosts().stream().map(l -> new LandedCostLineDto(l.getDescription(), l.getAmount(), l.getBasis(), l.getItemCode())).toList(),
                c.getItems().stream().map(LandedCostItemDto::of).toList());
        }
    }

    public record ShipmentPaperDto(String kind, String number, LocalDate receivedOn) { }

    public record ShipmentCostDto(String description, BigDecimal amount, CostBasis basis) { }

    /** costs: expected, in the base currency, net of recoverable tax. revision: of the file as the user saw it; null: not checked. */
    public record SaveShipmentRequest(List<@NotNull UUID> orderIds, @NotNull TransportMode mode, String carrier, String transportNumber, String containers, String port, String agent, String declarationNumber, String entryNumber, String notes,
                           LocalDate departedOn, LocalDate expectedOn, LocalDate arrivedOn, LocalDate freeUntil, LocalDate clearedOn,
                           List<@NotNull ShipmentPaperDto> papers, List<@NotNull ShipmentCostDto> costs, Integer revision) { }

    public record ShipmentOrderDto(UUID orderId, String orderNumber, String supplierName) {
        static List<ShipmentOrderDto> of(Shipment s) { return s.getOrders().stream().map(o -> new ShipmentOrderDto(o.getOrderId(), o.getOrderNumber(), o.getSupplierName())).toList(); }
    }

    public record ShipmentReceiptDto(UUID receiptId, String receiptNumber, String orderNumber, LocalDate date, ApprovalStatus status, boolean posted) { }

    public record ShipmentLandedCostDto(UUID landedCostId, String number, LocalDate date, BigDecimal total, ApprovalStatus status, boolean posted) { }

    public record ShipmentSummaryDto(UUID id, String number, ShipmentState state, boolean late, TransportMode mode, String carrier, String transportNumber, String port, LocalDate expectedOn,
                           LocalDate arrivedOn, LocalDate freeUntil, long papersMissing, List<ShipmentOrderDto> orders) {
        static ShipmentSummaryDto of(Shipment s, LocalDate today) {
            return new ShipmentSummaryDto(s.getId(), s.getNumber(), s.state(), s.isLate(today), s.getMode(), s.getCarrier(), s.getTransportNumber(), s.getPort(), s.getExpectedOn(),
                s.getArrivedOn(), s.getFreeUntil(), s.getPapers().stream().filter(p -> p.getReceivedOn() == null).count(), ShipmentOrderDto.of(s));
        }
    }

    /** actualCosts: of the posted landed costs of its receipts. items: what came in, less what went back, and what it really cost. */
    public record ShipmentDto(UUID id, String number, ShipmentState state, boolean late, TransportMode mode, String carrier, String transportNumber, String containers, String port, String agent, String declarationNumber, String entryNumber, String notes,
                           LocalDate departedOn, LocalDate expectedOn, LocalDate arrivedOn, LocalDate freeUntil, LocalDate clearedOn, OffsetDateTime closedAt, String closedBy,
                           String createdBy, OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt, int revision, BigDecimal expectedCosts, BigDecimal actualCosts,
                           List<ShipmentOrderDto> orders, List<ShipmentPaperDto> papers, List<ShipmentCostDto> costs, List<ShipmentReceiptDto> receipts,
                           List<ShipmentLandedCostDto> landedCosts, List<LandedCostItemDto> items) {
        static ShipmentDto of(Shipment s, List<GoodsReceipt> receipts, List<LandedCost> landed, List<LandedCostItemDto> items, LocalDate today) {
            return new ShipmentDto(s.getId(), s.getNumber(), s.state(), s.isLate(today), s.getMode(), s.getCarrier(), s.getTransportNumber(), s.getContainers(), s.getPort(), s.getAgent(), s.getDeclarationNumber(), s.getEntryNumber(), s.getNotes(),
                s.getDepartedOn(), s.getExpectedOn(), s.getArrivedOn(), s.getFreeUntil(), s.getClearedOn(), s.getClosedAt(), s.getClosedBy(),
                s.getCreatedBy(), s.getCreatedAt(), s.lastChangedBy(), s.changedAt(), s.getRevision(),
                s.getCosts().stream().map(ShipmentCost::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add),
                landed.stream().filter(LandedCost::isPosted).map(LandedCost::getTotal).reduce(BigDecimal.ZERO, BigDecimal::add),
                ShipmentOrderDto.of(s), s.getPapers().stream().map(p -> new ShipmentPaperDto(p.getKind(), p.getNumber(), p.getReceivedOn())).toList(),
                s.getCosts().stream().map(c -> new ShipmentCostDto(c.getDescription(), c.getAmount(), c.getBasis())).toList(),
                receipts.stream().map(r -> new ShipmentReceiptDto(r.getId(), r.getNumber(), r.getOrderNumber(), r.getDate(), r.getStatus(), r.isPosted())).toList(),
                landed.stream().map(c -> new ShipmentLandedCostDto(c.getId(), c.getNumber(), c.getDate(), c.getTotal(), c.getStatus(), c.isPosted())).toList(), items);
        }
    }

    public record PurchaseChoiceDto(String code, String name, boolean isActive) { }

    /** tracksBatches: receiving it needs batches. */
    public record PurchaseItemChoiceDto(String code, String name, boolean isActive, boolean tracksBatches) { }

    public record PurchaseSupplierChoiceDto(String code, String name, String currencyCode, boolean isActive) { }

    public record PurchaseTaxChoiceDto(String code, String name, BigDecimal rate) { }

    /** Suppliers, items and warehouses also when no longer in use: old records still name them. accounts: Expense and asset accounts, for what is not kept in stock. */
    public record PurchaseChoicesDto(List<PurchaseSupplierChoiceDto> suppliers, List<PurchaseItemChoiceDto> items, List<PurchaseChoiceDto> warehouses,
                           List<PurchaseChoiceDto> accounts, List<PurchaseTaxChoiceDto> taxCodes) { }
}
