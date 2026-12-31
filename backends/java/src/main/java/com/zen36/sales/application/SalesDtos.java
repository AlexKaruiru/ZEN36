package com.zen36.sales.application;

import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.inventory.contracts.Offers.OfferKind;
import com.zen36.sales.domain.*;
import jakarta.validation.Valid;
import jakarta.validation.constraints.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;

/** Request and response shapes, field for field the same as the .NET DTOs (camelCase JSON). changedBy = the maker. */
public final class SalesDtos {

    private SalesDtos() { }

    /** customerCode: Null: not a customer yet; then CustomerName and CurrencyCode say who and in what. */
    public record CreateSalesQuoteRequest(@Size(max = 20) String customerCode, @Size(max = 200) String customerName, String currencyCode, @NotNull LocalDate quoteDate,
                           @NotNull LocalDate validUntil, @Size(max = 50) String reference, @Size(max = 500) String notes,
                           @NotEmpty @Size(max = SalesOrder.MAX_LINES) List<@NotNull @Valid OrderLineRequest> lines, Boolean withOffers) { }

    public record DeclineQuoteRequest(String reason) { }

    public record ExtendQuoteRequest(@NotNull LocalDate validUntil) { }

    public record SalesQuoteLineDto(int lineNo, String itemCode, String incomeAccountCode, String description, BigDecimal quantity, BigDecimal basePrice,
                           BigDecimal discountPercent, BigDecimal unitPrice, BigDecimal agreedPrice, String taxCode, BigDecimal net, BigDecimal tax, String offerCode, String offerName) {
        static SalesQuoteLineDto of(SalesQuoteLine l) {
            return new SalesQuoteLineDto(l.getLineNo(), l.getItemCode(), l.getIncomeAccountCode(), l.getDescription(), l.getQuantity(), l.getBasePrice(),
                l.getDiscountPercent(), l.getUnitPrice(), l.getAgreedPrice(), l.getTaxCode(), l.getNet(), l.getTax(), l.getOfferCode(), l.getOfferName());
        }
    }

    public record SalesQuoteDto(UUID id, String number, String customerCode, String customerName, String currencyCode, LocalDate quoteDate, LocalDate validUntil,
                           String reference, String notes, QuoteOutcome outcome, String declineReason, UUID orderId, String orderNumber, BigDecimal netTotal,
                           BigDecimal taxTotal, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String createdBy,
                           OffsetDateTime createdAt, String changedBy, OffsetDateTime changedAt, List<SalesQuoteLineDto> lines) {
        static SalesQuoteDto of(SalesQuote q) {
            return new SalesQuoteDto(q.getId(), q.getNumber(), q.getCustomerCode(), q.getCustomerName(), q.getCurrencyCode(), q.getQuoteDate(), q.getValidUntil(),
                q.getReference(), q.getNotes(), q.getOutcome(), q.getDeclineReason(), q.getOrderId(), q.getOrderNumber(), q.getNetTotal(), q.getTaxTotal(), q.getStatus(),
                q.getVerifiedBy(), q.getVerifiedAt(), q.getVerifierRemarks(), q.getCreatedBy(), q.getCreatedAt(), q.getMaker(), q.changedAt(),
                q.getLines().stream().map(SalesQuoteLineDto::of).toList());
        }
    }

    public record CreatePriceListRequest(String code, String name, String currencyCode, boolean isDefault) { }

    public record UpdatePriceListRequest(String name, boolean isDefault, boolean isActive) { }

    /** minQuantity: 0: for any quantity. */
    public record PriceRequest(String itemCode, BigDecimal minQuantity, @NotNull LocalDate effectiveFrom, @NotNull BigDecimal unitPrice) { }

    public record SetPricesRequest(List<@NotNull @Valid PriceRequest> prices) { }

    /** customers: how many have it as their own. */
    public record PriceListDto(String code, String name, String currencyCode, boolean isDefault, boolean isActive, int customers) {
        static PriceListDto of(PriceList l, int customers) { return new PriceListDto(l.getCode(), l.getName(), l.getCurrencyCode(), l.isDefault(), l.isActive(), customers); }
    }

    public record ListPriceDto(UUID id, String itemCode, BigDecimal minQuantity, LocalDate effectiveFrom, BigDecimal unitPrice, String lastChangedBy) {
        static ListPriceDto of(ListPrice p) { return new ListPriceDto(p.getId(), p.getItemCode(), p.getMinQuantity(), p.getEffectiveFrom(), p.getUnitPrice(), p.lastChangedBy()); }
    }

    /** By item and quantity, the newest first. */
    public record PriceListPricesDto(PriceListDto list, List<ListPriceDto> prices) {
        static PriceListPricesDto of(PriceList l, int customers) {
            return new PriceListPricesDto(PriceListDto.of(l, customers), l.getPrices().stream().sorted(Comparator.comparing(ListPrice::getItemCode).thenComparing(ListPrice::getMinQuantity)
                .thenComparing(ListPrice::getEffectiveFrom, Comparator.reverseOrder())).map(ListPriceDto::of).toList());
        }
    }

    /** No list and no discount: the customer has no terms of their own. */
    public record SetCustomerTermsRequest(String priceListCode, BigDecimal discountPercent) { }

    public record CustomerTermsDto(String customerCode, String priceListCode, BigDecimal discountPercent) { }

    public record SalePriceDto(String itemCode, BigDecimal minQuantity, BigDecimal unitPrice) { }

    /** value: percent, or money with tax. items: none for everything. */
    public record SaleOfferDto(String code, String name, OfferKind kind, BigDecimal value, Integer quantity, Integer freeQuantity, List<String> items) { }

    /** What to propose on a quote or order: the price for the highest quantity reached, less the discount. */
    public record SalePricesDto(String priceListCode, String priceListName, BigDecimal discountPercent, List<SalePriceDto> prices, List<SaleOfferDto> offers) { }

    public record SalesChoiceDto(String code, String name, boolean isActive) { }

    /** taxCode: the tax it is normally sold with; a form fills it in. */
    public record SalesItemChoiceDto(String code, String name, boolean isActive, String taxCode) { }

    public record SalesCustomerChoiceDto(String code, String name, String currencyCode, boolean isActive) { }

    public record SalesTaxChoiceDto(String code, String name, BigDecimal rate) { }

    /** Items, warehouses and customers also when no longer in use: old records still name them. */
    public record SalesChoicesDto(String baseCurrencyCode, List<SalesCustomerChoiceDto> customers, List<SalesItemChoiceDto> items, List<SalesChoiceDto> warehouses,
                           List<SalesChoiceDto> incomeAccounts, List<SalesTaxChoiceDto> taxCodes) { }

    /** Every line has an income account; a stock line also has an item code. unitPrice: Before the discount. */
    public record OrderLineRequest(String itemCode, String incomeAccountCode, String description, @NotNull BigDecimal quantity, @NotNull BigDecimal unitPrice, String taxCode,
                           BigDecimal discountPercent) { }

    /** allowOverCredit: approve although the customer owes too much or pays too late; needs sales.credit.override and remarks. */
    public record ApproveSalesOrderRequest(String remarks, OffsetDateTime changedAt, Boolean allowOverCredit) { }

    /** credit: null when the company does not check it; stock: what still has to be delivered, by item. */
    public record SalesOrderChecksDto(OrderCreditDto credit, List<OrderStockDto> stock) { }

    /** In the customer's currency, tax included. reason: why it is stopped; null when it is not. */
    public record OrderCreditDto(BigDecimal limit, BigDecimal owes, BigDecimal otherOrders, BigDecimal thisOrder, BigDecimal wouldOwe, BigDecimal overdue, int daysLate, int daysAllowed,
                           boolean overLimit, boolean tooLate, String reason) {
        static OrderCreditDto of(CustomerStanding s) {
            return s == null ? null : new OrderCreditDto(s.limit(), s.owes(), s.otherOrders(), s.thisOrder(), s.wouldOwe(), s.overdue(), s.daysLate(), s.daysAllowed(), s.overLimit(), s.tooLate(),
                s.isGood() ? null : s.reason());
        }
    }

    /** reserved: for orders approved before this one. */
    public record OrderStockDto(String itemCode, BigDecimal needed, BigDecimal onHand, BigDecimal reserved, BigDecimal free, BigDecimal missing) {
        static OrderStockDto of(String itemCode, BigDecimal needed, BigDecimal onHand, BigDecimal reserved) {
            var free = onHand.subtract(reserved).max(BigDecimal.ZERO);
            return new OrderStockDto(itemCode, needed, onHand, reserved, free, needed.subtract(free).max(BigDecimal.ZERO));
        }
    }

    /** quoteId: Made from this quote, which is then accepted. Kept when the order is corrected. withOffers: takes off the offers of the day of the order; made from a quote, what was quoted. */
    public record CreateSalesOrderRequest(@NotBlank @Size(max = 20) String customerCode, @NotNull LocalDate orderDate, LocalDate expectedDate,
                           @Size(max = 30) String warehouseCode, @Size(max = 50) String reference, @Size(max = 500) String notes,
                           @NotEmpty @Size(max = SalesOrder.MAX_LINES) List<@NotNull @Valid OrderLineRequest> lines, UUID quoteId, Boolean withOffers) { }

    /** basePrice: Before the discount; UnitPrice is after it; agreedPrice: What the customer pays by price list and terms; null: no price is kept. */
    public record SalesOrderLineDto(int lineNo, String itemCode, String incomeAccountCode, String description, BigDecimal quantity, BigDecimal basePrice,
                           BigDecimal discountPercent, BigDecimal unitPrice, BigDecimal agreedPrice, String taxCode, BigDecimal net, BigDecimal delivered,
                           BigDecimal invoiced, BigDecimal returned, String offerCode, String offerName) {
        static SalesOrderLineDto of(SalesOrderLine l) {
            return new SalesOrderLineDto(l.getLineNo(), l.getItemCode(), l.getIncomeAccountCode(), l.getDescription(), l.getQuantity(), l.getBasePrice(),
                l.getDiscountPercent(), l.getUnitPrice(), l.getAgreedPrice(), l.getTaxCode(), l.getNet(), l.getDelivered(), l.getInvoiced(), l.getReturned(),
                l.getOfferCode(), l.getOfferName());
        }
    }

    public record SalesOrderDto(UUID id, String number, String customerCode, String customerName, String currencyCode, LocalDate orderDate, LocalDate expectedDate,
                           String warehouseCode, String reference, String notes, UUID quoteId, String quoteNumber, OrderState state, BigDecimal netTotal,
                           ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks, String createdBy, OffsetDateTime createdAt,
                           String changedBy, OffsetDateTime changedAt, List<SalesOrderLineDto> lines, String creditException) {
        static SalesOrderDto of(SalesOrder o) {
            return new SalesOrderDto(o.getId(), o.getNumber(), o.getCustomerCode(), o.getCustomerName(), o.getCurrencyCode(), o.getOrderDate(), o.getExpectedDate(),
                o.getWarehouseCode(), o.getReference(), o.getNotes(), o.getQuoteId(), o.getQuoteNumber(), o.getState(), o.getNetTotal(), o.getStatus(), o.getVerifiedBy(),
                o.getVerifiedAt(), o.getVerifierRemarks(), o.getCreatedBy(), o.getCreatedAt(), o.getMaker(), o.changedAt(),
                o.getLines().stream().map(SalesOrderLineDto::of).toList(), o.getCreditException());
        }
    }

    public record DeliveryLineRequest(int lineNo, @NotNull BigDecimal quantity) { }

    public record CreateDeliveryRequest(@NotNull UUID orderId, @NotNull LocalDate date, @Size(max = 500) String notes,
                           @NotEmpty List<@NotNull @Valid DeliveryLineRequest> lines) { }

    public record DeliveryLineDto(int orderLineNo, String itemCode, String description, BigDecimal quantity, BigDecimal unitPrice) {
        static DeliveryLineDto of(DeliveryLine l) {
            return new DeliveryLineDto(l.getOrderLineNo(), l.getItemCode(), l.getDescription(), l.getQuantity(), l.getUnitPrice());
        }
    }

    public record DeliveryDto(UUID id, String number, UUID orderId, String orderNumber, LocalDate date, String warehouseCode, String notes, String stockDocumentNumber,
                           OffsetDateTime postedAt, String postingError, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks,
                           String createdBy, OffsetDateTime createdAt, List<DeliveryLineDto> lines) {
        static DeliveryDto of(Delivery r) {
            return new DeliveryDto(r.getId(), r.getNumber(), r.getOrderId(), r.getOrderNumber(), r.getDate(), r.getWarehouseCode(), r.getNotes(), r.getStockDocumentNumber(),
                r.getPostedAt(), r.getPostingError(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(), r.getCreatedBy(), r.getCreatedAt(),
                r.getLines().stream().map(DeliveryLineDto::of).toList());
        }
    }

    public record InvoiceLineRequest(int lineNo, @NotNull BigDecimal quantity) { }

    public record CreateSalesInvoiceRequest(@NotNull UUID orderId, @NotNull LocalDate invoiceDate, @NotEmpty List<@NotNull @Valid InvoiceLineRequest> lines) { }

    public record SalesInvoiceLineDto(int orderLineNo, BigDecimal quantity, BigDecimal unitPrice) {
        static SalesInvoiceLineDto of(SalesInvoiceLine l) {
            return new SalesInvoiceLineDto(l.getOrderLineNo(), l.getQuantity(), l.getUnitPrice());
        }
    }

    public record SalesInvoiceDto(UUID id, String number, UUID orderId, String orderNumber, String customerCode, LocalDate invoiceDate, UUID arInvoiceId,
                           String arInvoiceNumber, BigDecimal grossTotal, String createdBy, OffsetDateTime createdAt, List<SalesInvoiceLineDto> lines) {
        static SalesInvoiceDto of(SalesInvoice i) {
            return new SalesInvoiceDto(i.getId(), i.getNumber(), i.getOrderId(), i.getOrderNumber(), i.getCustomerCode(), i.getInvoiceDate(), i.getArInvoiceId(),
                i.getArInvoiceNumber(), i.getGrossTotal(), i.getCreatedBy(), i.getCreatedAt(), i.getLines().stream().map(SalesInvoiceLineDto::of).toList());
        }
    }

    /** toStock: False: cannot be sold again. */
    public record ReturnLineRequest(int lineNo, @NotNull BigDecimal quantity, boolean toStock) { }

    /** invoiceId: The sales invoice to credit; null when it was not invoiced yet. */
    public record CreateSalesReturnRequest(@NotNull UUID deliveryId, UUID invoiceId, @NotNull LocalDate date, @NotBlank @Size(max = 200) String reason,
                           @NotEmpty List<@NotNull @Valid ReturnLineRequest> lines) { }

    public record SalesReturnLineDto(int orderLineNo, String itemCode, String description, BigDecimal quantity, BigDecimal unitPrice, boolean toStock) {
        static SalesReturnLineDto of(SalesReturnLine l) {
            return new SalesReturnLineDto(l.getOrderLineNo(), l.getItemCode(), l.getDescription(), l.getQuantity(), l.getUnitPrice(), l.isToStock());
        }
    }

    public record SalesReturnDto(UUID id, String number, UUID orderId, String orderNumber, String customerCode, UUID deliveryId, String deliveryNumber, UUID invoiceId,
                           String invoiceNumber, LocalDate date, String reason, UUID creditNoteId, String creditNoteNumber, String stockDocumentNumber,
                           OffsetDateTime postedAt, String postingError, ApprovalStatus status, String verifiedBy, OffsetDateTime verifiedAt, String verifierRemarks,
                           String createdBy, OffsetDateTime createdAt, List<SalesReturnLineDto> lines) {
        static SalesReturnDto of(SalesReturn r) {
            return new SalesReturnDto(r.getId(), r.getNumber(), r.getOrderId(), r.getOrderNumber(), r.getCustomerCode(), r.getDeliveryId(), r.getDeliveryNumber(),
                r.getInvoiceId(), r.getInvoiceNumber(), r.getDate(), r.getReason(), r.getCreditNoteId(), r.getCreditNoteNumber(), r.getStockDocumentNumber(), r.getPostedAt(),
                r.getPostingError(), r.getStatus(), r.getVerifiedBy(), r.getVerifiedAt(), r.getVerifierRemarks(), r.getCreatedBy(), r.getCreatedAt(),
                r.getLines().stream().map(SalesReturnLineDto::of).toList());
        }
    }
}
