package com.zen36.sales.api;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.security.RequirePermission;
import com.zen36.sales.application.PriceService;
import com.zen36.sales.application.QuoteService;
import com.zen36.sales.application.SalesChoicesService;
import com.zen36.sales.application.SalesDtos.*;
import com.zen36.sales.application.SalesReturnService;
import com.zen36.sales.application.SellingService;
import com.zen36.sales.domain.OrderState;
import com.zen36.sales.domain.QuoteOutcome;
import com.zen36.sales.domain.SalesErrors;
import jakarta.validation.Valid;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;

/** The 42 sales routes of the contract, the same as the controllers of Zen36.Modules.Sales. */
public final class SalesControllers {

    private SalesControllers() { }

    @RestController
    @RequestMapping("/api/v1/sales/quotes")
    public static class Quotes {

        private final QuoteService quotes;

        public Quotes(QuoteService quotes) { this.quotes = quotes; }

        @GetMapping
        @RequirePermission("sales.orders.view")
        public List<SalesQuoteDto> list(@RequestParam(required = false) QuoteOutcome outcome) { return quotes.list(outcome); }

        @GetMapping("/{id}")
        @RequirePermission("sales.orders.view")
        public SalesQuoteDto get(@PathVariable UUID id) { return quotes.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("sales.orders.edit")
        public SalesQuoteDto create(@Valid @RequestBody CreateSalesQuoteRequest request) { return quotes.create(request); }

        /** Corrects a quote that still waits for approval; it keeps its number and waits again. */
        @PutMapping("/{id}")
        @RequirePermission("sales.orders.edit")
        public SalesQuoteDto correct(@PathVariable UUID id, @Valid @RequestBody CreateSalesQuoteRequest request) { return quotes.correct(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("sales.orders.approve")
        public SalesQuoteDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return quotes.approve(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("sales.orders.approve")
        public SalesQuoteDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return quotes.reject(id, request); }

        /** The customer said no. */
        @PostMapping("/{id}/decline")
        @RequirePermission("sales.orders.edit")
        public SalesQuoteDto decline(@PathVariable UUID id, @Valid @RequestBody DeclineQuoteRequest request) { return quotes.decline(id, request); }

        /** The same prices for longer. */
        @PostMapping("/{id}/extend")
        @RequirePermission("sales.orders.edit")
        public SalesQuoteDto extend(@PathVariable UUID id, @Valid @RequestBody ExtendQuoteRequest request) { return quotes.extend(id, request); }
    }

    @RestController
    @RequestMapping("/api/v1/sales")
    public static class Prices {

        private final PriceService prices;
        private final SalesChoicesService choices;

        public Prices(PriceService prices, SalesChoicesService choices) {
            this.prices = prices;
            this.choices = choices;
        }

        /** What the sales forms offer, for users who may see neither the ledger nor the inventory. */
        @GetMapping("/choices")
        @RequirePermission("sales.orders.view")
        public SalesChoicesDto choices() { return choices.get(); }

        /** What to propose on a quote or order, for a customer or (without one) for anybody in a currency. */
        @GetMapping("/prices")
        @RequirePermission("sales.orders.view")
        public SalePricesDto propose(@RequestParam(required = false) String customerCode, @RequestParam(required = false) String currencyCode, @RequestParam LocalDate date) {
            return prices.propose(customerCode, currencyCode, date);
        }

        @GetMapping("/price-lists")
        @RequirePermission("sales.orders.view")
        public List<PriceListDto> list() { return prices.list(); }

        @GetMapping("/price-lists/{code}")
        @RequirePermission("sales.orders.view")
        public PriceListPricesDto get(@PathVariable String code) { return prices.get(code); }

        @PostMapping("/price-lists")
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("sales.prices.edit")
        public PriceListPricesDto create(@Valid @RequestBody CreatePriceListRequest request) { return prices.create(request); }

        @PutMapping("/price-lists/{code}")
        @RequirePermission("sales.prices.edit")
        public PriceListPricesDto update(@PathVariable String code, @Valid @RequestBody UpdatePriceListRequest request) { return prices.update(code, request); }

        /** Adds prices, or corrects those with the same item, quantity and day. All of them or none. */
        @PostMapping("/price-lists/{code}/prices")
        @RequirePermission("sales.prices.edit")
        public PriceListPricesDto setPrices(@PathVariable String code, @Valid @RequestBody SetPricesRequest request) { return prices.setPrices(code, request); }

        @DeleteMapping("/price-lists/{code}/prices/{priceId}")
        @RequirePermission("sales.prices.edit")
        public PriceListPricesDto removePrice(@PathVariable String code, @PathVariable UUID priceId) { return prices.removePrice(code, priceId); }

        @GetMapping("/customer-terms")
        @RequirePermission("sales.orders.view")
        public List<CustomerTermsDto> terms() { return prices.listTerms(); }

        /** A price list and a discount of the customer's own; neither: back to what everybody has. */
        @PutMapping("/customer-terms/{customerCode}")
        @RequirePermission("sales.prices.edit")
        public CustomerTermsDto setTerms(@PathVariable String customerCode, @Valid @RequestBody SetCustomerTermsRequest request) {
            return prices.setTerms(customerCode, request);
        }
    }

    @RestController
    @RequestMapping("/api/v1/sales/sales-orders")
    public static class SalesOrders {

        private final SellingService selling;

        public SalesOrders(SellingService selling) { this.selling = selling; }

        @GetMapping
        @RequirePermission("sales.orders.view")
        public List<SalesOrderDto> list(@RequestParam(required = false) String customerCode, @RequestParam(required = false) OrderState state) {
            return selling.listOrders(customerCode, state);
        }

        @GetMapping("/{id}")
        @RequirePermission("sales.orders.view")
        public SalesOrderDto get(@PathVariable UUID id) { return selling.getOrder(id); }

        /** The customer's credit and the stock for this order. */
        @GetMapping("/{id}/checks")
        @RequirePermission("sales.orders.view")
        public SalesOrderChecksDto checks(@PathVariable UUID id) { return selling.checkOrder(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("sales.orders.edit")
        public SalesOrderDto create(@Valid @RequestBody CreateSalesOrderRequest request) { return selling.createOrder(request); }

        /** Corrects an order that still waits for approval. It keeps its number and waits again, for someone other than whoever corrected it. */
        @PutMapping("/{id}")
        @RequirePermission("sales.orders.edit")
        public SalesOrderDto correct(@PathVariable UUID id, @Valid @RequestBody CreateSalesOrderRequest request) { return selling.correctOrder(id, request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("sales.orders.approve")
        public SalesOrderDto approve(@PathVariable UUID id, @RequestBody(required = false) ApproveSalesOrderRequest request) { return selling.approveOrder(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("sales.orders.approve")
        public SalesOrderDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return selling.rejectOrder(id, request); }

        /** Short-close: nothing more is expected on this order. */
        @PostMapping("/{id}/close")
        @RequirePermission("sales.orders.edit")
        public SalesOrderDto close(@PathVariable UUID id) { return selling.closeOrder(id); }

        /** Cancel an approved order that has no deliveries. */
        @PostMapping("/{id}/cancel")
        @RequirePermission("sales.orders.edit")
        public SalesOrderDto cancel(@PathVariable UUID id) { return selling.cancelOrder(id); }
    }

    @RestController
    @RequestMapping("/api/v1/sales/deliveries")
    public static class Deliveries {

        private final SellingService selling;

        public Deliveries(SellingService selling) { this.selling = selling; }

        @GetMapping
        @RequirePermission("sales.orders.view")
        public List<DeliveryDto> list(@RequestParam(required = false) UUID orderId) { return selling.listDeliveries(orderId); }

        @GetMapping("/{id}")
        @RequirePermission("sales.orders.view")
        public DeliveryDto get(@PathVariable UUID id) { return selling.getDelivery(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("sales.deliveries.edit")
        public DeliveryDto create(@Valid @RequestBody CreateDeliveryRequest request) { return selling.createDelivery(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("sales.deliveries.approve")
        public DeliveryDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return selling.approveDelivery(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("sales.deliveries.approve")
        public DeliveryDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return selling.rejectDelivery(id, request); }

        /** Retry sending an approved delivery to inventory (after fixing why it was refused). */
        @PostMapping("/{id}/post")
        @RequirePermission("sales.deliveries.approve")
        public DeliveryDto post(@PathVariable UUID id) {
            var delivery = selling.postDelivery(id);
            if (delivery.postingError() != null) {
                throw SalesErrors.postingFailed(delivery.number(), delivery.postingError()).toException(); // saved by now; the caller still has to hear about it
            }
            return delivery;
        }
    }

    @RestController
    @RequestMapping("/api/v1/sales/sales-invoices")
    public static class SalesInvoices {

        private final SellingService selling;

        public SalesInvoices(SellingService selling) { this.selling = selling; }

        @GetMapping
        @RequirePermission("sales.orders.view")
        public List<SalesInvoiceDto> list(@RequestParam(required = false) UUID orderId) { return selling.listInvoices(orderId); }

        @GetMapping("/{id}")
        @RequirePermission("sales.orders.view")
        public SalesInvoiceDto get(@PathVariable UUID id) { return selling.getInvoice(id); }

        /** Invoice delivered quantities at the order price; books an AR invoice (finance approves it). */
        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("sales.invoices.create")
        public SalesInvoiceDto create(@Valid @RequestBody CreateSalesInvoiceRequest request) { return selling.createInvoice(request); }
    }

    @RestController
    @RequestMapping("/api/v1/sales/returns")
    public static class SalesReturns {

        private final SalesReturnService returns;

        public SalesReturns(SalesReturnService returns) { this.returns = returns; }

        @GetMapping
        @RequirePermission("sales.orders.view")
        public List<SalesReturnDto> list(@RequestParam(required = false) UUID orderId) { return returns.list(orderId); }

        @GetMapping("/{id}")
        @RequirePermission("sales.orders.view")
        public SalesReturnDto get(@PathVariable UUID id) { return returns.get(id); }

        @PostMapping
        @ResponseStatus(HttpStatus.CREATED)
        @RequirePermission("sales.deliveries.edit")
        public SalesReturnDto create(@Valid @RequestBody CreateSalesReturnRequest request) { return returns.create(request); }

        @PostMapping("/{id}/approve")
        @RequirePermission("sales.deliveries.approve")
        public SalesReturnDto approve(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return returns.approve(id, request); }

        @PostMapping("/{id}/reject")
        @RequirePermission("sales.deliveries.approve")
        public SalesReturnDto reject(@PathVariable UUID id, @RequestBody(required = false) ApprovalDecisionRequest request) { return returns.reject(id, request); }

        /** Books an approved return again (after fixing why it was refused). */
        @PostMapping("/{id}/post")
        @RequirePermission("sales.deliveries.approve")
        public SalesReturnDto post(@PathVariable UUID id) {
            var back = returns.post(id);
            if (back.postingError() != null) {
                throw SalesErrors.returnPostingFailed(back.number(), back.postingError()).toException(); // saved by now; the caller still has to hear about it
            }
            return back;
        }
    }
}
