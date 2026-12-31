package com.zen36.sales.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.inventory.contracts.StockMovements.*;
import com.zen36.inventory.contracts.StockMovements;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.Receivables.CreateInvoiceCommand;
import com.zen36.ledger.contracts.Receivables.CustomerInfo;
import com.zen36.ledger.contracts.Receivables.Line;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.sales.application.SalesDtos.*;
import com.zen36.sales.domain.*;
import com.zen36.sales.domain.SalesOrder.Terms;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.util.List;
import java.util.UUID;
import java.util.function.BiConsumer;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Order, deliver, invoice. Deliveries take stock out once per delivery (its source key); invoices become invoices in receivables, found again by our
 * SIV number as reference if our own save was lost. Each of those commits on its own.
 */
// Not yet: invoicing straight from an order without a delivery (services), drop-ship.
@Service
@Transactional
public class SellingService {

    static final String SOURCE_MODULE = "sales";
    static final int LIST_LIMIT = 500;

    private final Store store;
    private final DocumentNumbers numbers;
    private final Receivables receivables;
    private final SaleLineChecks checks;
    private final SaleOffers offers;
    private final OrderChecks orderChecks;
    private final PriceService prices;
    private final StockMovements stock;
    private final ChartOfAccounts chart;
    private final OwnTransaction ownTransaction;
    private final ApprovalPolicy approvals;
    private final Live<SalesOptions> options;

    SellingService(Store store, DocumentNumbers numbers, Receivables receivables, SaleLineChecks checks, SaleOffers offers, OrderChecks orderChecks, PriceService prices, StockMovements stock,
                   ChartOfAccounts chart, OwnTransaction ownTransaction, ApprovalPolicy approvals, Live<SalesOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.receivables = receivables;
        this.checks = checks;
        this.offers = offers;
        this.orderChecks = orderChecks;
        this.prices = prices;
        this.stock = stock;
        this.chart = chart;
        this.ownTransaction = ownTransaction;
        this.approvals = approvals;
        this.options = options;
    }

    // ---- Orders

    /** customerCode, state: null = all. */
    @Transactional(readOnly = true)
    public List<SalesOrderDto> listOrders(String customerCode, OrderState state) {
        return store.top(SalesOrder.class, LIST_LIMIT, "select o from SalesOrder o where (?1 = '' or o.customerCode = ?1) and (?2 is null or o.state = ?2) order by o.number desc",
            code(customerCode), state).stream().map(SalesOrderDto::of).toList();
    }

    @Transactional(readOnly = true)
    public SalesOrderDto getOrder(UUID id) { return SalesOrderDto.of(found(store.find(SalesOrder.class, id), id)); }

    public SalesOrderDto createOrder(CreateSalesOrderRequest r) { return SalesOrderDto.of(save(null, r)); }

    /** While it waits for approval, with the same checks as a new one. The quote it was made from stays. */
    public SalesOrderDto correctOrder(UUID id, CreateSalesOrderRequest r) { return SalesOrderDto.of(save(id, r)); }

    private SalesOrder save(UUID correctId, CreateSalesOrderRequest r) {
        var customer = customer(receivables, r.customerCode());
        checks.check(r.lines());
        checks.checkWarehouse(r.lines(), r.warehouseCode());
        var existing = correctId == null ? null : lockOrder(correctId);
        var quoteId = existing == null ? r.quoteId() : existing.getQuoteId();
        var quote = quoteId == null ? null : QuoteService.found(store.lock(SalesQuote.class, quoteId), quoteId);
        var lines = SaleLineChecks.inputs(r.lines(), prices.pricesFor(customer.code(), customer.currencyCode(), r.orderDate()));
        if (Boolean.TRUE.equals(r.withOffers())) {
            lines = quote == null ? offers.takeOff(lines, customer.currencyCode(), r.orderDate()) : SaleOffers.asQuoted(lines, quote);
        }
        var created = SalesOrder.create(existing != null ? existing.getNumber() : numbers.next("sales", "SO", "SO"), customer,
            new Terms(r.orderDate(), r.expectedDate(), r.warehouseCode(), r.reference(), r.notes(), lines), options.get().amountDecimals());
        var order = existing != null ? existing : created;
        if (existing != null) {
            existing.correct(created, store::flush);
            store.flush(); // before it can be approved by policy: lines change only while it waits
        } else if (quote != null) {
            order.madeFrom(quote, BusinessTime.today());
        }
        // Where nobody has to approve, an order the customer has no credit for still waits for someone who may allow it.
        lockCredit(order);
        var standing = orderChecks.standing(order);
        if (standing == null || standing.isGood()) {
            approvals.apply(order, SalesOrder.RECORD_TYPE);
        }
        if (existing == null) {
            store.add(order);
        }
        store.flush();
        return order;
    }

    /** An active customer, or refused. */
    static CustomerInfo customer(Receivables receivables, String code) {
        var customer = receivables.customer(code);
        if (customer == null) {
            throw SalesErrors.customerNotFound(code).toException();
        }
        if (!customer.isActive()) {
            throw SalesErrors.customerInactive(customer.code()).toException();
        }
        return customer;
    }

    /** The customer's credit and the stock for an order, before someone approves or delivers it. */
    @Transactional(readOnly = true)
    public SalesOrderChecksDto checkOrder(UUID id) {
        var order = found(store.find(SalesOrder.class, id), id);
        return new SalesOrderChecksDto(OrderCreditDto.of(orderChecks.standing(order)), orderChecks.stock(order));
    }

    /** Checks the customer's credit first: over it, only someone who may allow it approves, and says why. */
    public SalesOrderDto approveOrder(UUID id, ApproveSalesOrderRequest request) {
        var r = request == null ? new ApproveSalesOrderRequest(null, null, null) : request;
        return change(id, order -> {
            lockCredit(order);
            var standing = order.getStatus() == ApprovalStatus.Pending ? orderChecks.standing(order) : null;
            if (standing != null && !standing.isGood()) {
                if (!Boolean.TRUE.equals(r.allowOverCredit())) {
                    throw SalesErrors.creditStopped(order.getCustomerName(), standing.reason()).toException();
                }
                if (!CurrentUser.get().has("sales.credit.override")) {
                    throw SalesErrors.CREDIT_NOT_ALLOWED.toException();
                }
                if (clean(r.remarks()) == null) {
                    throw SalesErrors.CREDIT_REASON_REQUIRED.toException();
                }
                order.allowCredit(standing);
            }
            ApprovalDecisionRequest.approve(order, new ApprovalDecisionRequest(r.remarks(), r.changedAt()));
        });
    }

    /** Two orders of one customer at once: the second sees the first. */
    private void lockCredit(SalesOrder order) { numbers.lock("sales.credit:" + order.getCustomerCode()); }

    public SalesOrderDto rejectOrder(UUID id, ApprovalDecisionRequest decision) { return change(id, o -> ApprovalDecisionRequest.reject(o, decision)); }

    public SalesOrderDto closeOrder(UUID id) { return change(id, SalesOrder::close); }

    public SalesOrderDto cancelOrder(UUID id) { return change(id, SalesOrder::cancel); }

    private SalesOrderDto change(UUID id, Consumer<SalesOrder> work) {
        var order = lockOrder(id);
        work.accept(order);
        if (order.getQuoteId() != null && (order.getStatus() == ApprovalStatus.Rejected || order.getState() == OrderState.Cancelled)) {
            store.lock(SalesQuote.class, order.getQuoteId()).reopen(order.getId()); // the customer can still take it
        }
        store.flush();
        return SalesOrderDto.of(order);
    }

    /** Taken first, before its deliveries, invoices and returns: whoever changes what was delivered or invoiced waits here. */
    private SalesOrder lockOrder(UUID id) { return found(store.lock(SalesOrder.class, id), id); }

    private static SalesOrder found(SalesOrder order, UUID id) {
        if (order == null) {
            throw SalesErrors.orderNotFound(id).toException();
        }
        return order;
    }

    // ---- Deliveries

    /** orderId null = all. */
    @Transactional(readOnly = true)
    public List<DeliveryDto> listDeliveries(UUID orderId) {
        return store.top(Delivery.class, LIST_LIMIT, "select d from Delivery d where ?1 is null or d.orderId = ?1 order by d.number desc", orderId).stream().map(DeliveryDto::of).toList();
    }

    @Transactional(readOnly = true)
    public DeliveryDto getDelivery(UUID id) { return DeliveryDto.of(foundDelivery(id)); }

    public DeliveryDto createDelivery(CreateDeliveryRequest r) {
        var order = lockOrder(r.orderId());
        if (store.first(Delivery.class, "select d from Delivery d where d.orderId = ?1 and d.status <> ?2 and d.postedAt is null", order.getId(), ApprovalStatus.Rejected) != null) {
            throw SalesErrors.deliveryOpen(order.getNumber()).toException();
        }
        var delivery = Delivery.create(numbers.next("sales", "DN", "DN"), order, r.date(), r.notes(), r.lines().stream().map(l -> new LineQuantity(l.lineNo(), l.quantity())).toList());
        approvals.apply(delivery, Delivery.RECORD_TYPE);
        store.add(delivery);
        store.flush();
        postIfApproved(delivery, order);
        return DeliveryDto.of(delivery);
    }

    public DeliveryDto approveDelivery(UUID id, ApprovalDecisionRequest decision) {
        return changeDelivery(id, (delivery, order) -> {
            ApprovalDecisionRequest.approve(delivery, decision);
            postIfApproved(delivery, order);
        });
    }

    public DeliveryDto rejectDelivery(UUID id, ApprovalDecisionRequest decision) { return changeDelivery(id, (delivery, order) -> ApprovalDecisionRequest.reject(delivery, decision)); }

    /** Again, after inventory refused it. */
    public DeliveryDto postDelivery(UUID id) {
        return changeDelivery(id, (delivery, order) -> {
            if (!delivery.isReadyToPost()) {
                throw SalesErrors.notPostable(delivery.getNumber()).toException();
            }
            postIfApproved(delivery, order);
        });
    }

    private void postIfApproved(Delivery delivery, SalesOrder order) {
        if (!delivery.isReadyToPost()) {
            return;
        }
        order.checkDeliver(delivery.quantities());
        String stockNumber = null;
        var lines = delivery.getLines().stream().filter(l -> l.getItemCode() != null).map(l -> new IssueLine(l.getItemCode(), l.getQuantity())).toList();
        if (!lines.isEmpty()) {
            var promised = orderChecks.promisedToOthers(order, delivery);
            if (promised != null) {
                delivery.markPostingFailed(promised);
                store.flush();
                return;
            }
            var command = new IssueStock(new Source(delivery.sourceKey(), SOURCE_MODULE, delivery.getVerifiedBy(), delivery.getNumber()), delivery.getDate(), delivery.getWarehouseCode(),
                SalesAccounts.costOfSales(chart, options.get()), lines, order.getCustomerName());
            try {
                stockNumber = ownTransaction.run(() -> stock.issue(command)).numberOrRefusal();
            } catch (DomainException refused) {
                delivery.markPostingFailed(refused.error().message());
                store.flush();
                return;
            }
        }
        order.deliver(delivery.quantities());
        delivery.markPosted(stockNumber);
        store.flush();
    }

    private DeliveryDto changeDelivery(UUID id, BiConsumer<Delivery, SalesOrder> work) {
        var order = lockOrder(foundDelivery(id).getOrderId());
        var delivery = store.lock(Delivery.class, id);
        work.accept(delivery, order);
        store.flush();
        return DeliveryDto.of(delivery);
    }

    private Delivery foundDelivery(UUID id) {
        var delivery = store.find(Delivery.class, id);
        if (delivery == null) {
            throw SalesErrors.deliveryNotFound(id).toException();
        }
        return delivery;
    }

    // ---- Invoices

    /** orderId null = all. */
    @Transactional(readOnly = true)
    public List<SalesInvoiceDto> listInvoices(UUID orderId) {
        return store.top(SalesInvoice.class, LIST_LIMIT, "select i from SalesInvoice i where ?1 is null or i.orderId = ?1 order by i.number desc", orderId).stream()
            .map(SalesInvoiceDto::of).toList();
    }

    @Transactional(readOnly = true)
    public SalesInvoiceDto getInvoice(UUID id) {
        var invoice = store.find(SalesInvoice.class, id);
        if (invoice == null) {
            throw SalesErrors.invoiceNotFound(id).toException();
        }
        return SalesInvoiceDto.of(invoice);
    }

    public SalesInvoiceDto createInvoice(CreateSalesInvoiceRequest r) {
        var order = lockOrder(r.orderId());
        var number = numbers.next("sales", "SIV", "SIV");
        var invoice = SalesInvoice.create(number, order, r.invoiceDate(), r.lines().stream().map(l -> new LineQuantity(l.lineNo(), l.quantity())).toList());
        // One with our number may exist already, if our last save was lost after it was made (the counter rolled back with that save, so the number comes round again).
        var existing = receivables.findInvoice(order.getCustomerCode(), number);
        if (existing != null) {
            invoice.linkArInvoice(existing.invoiceId(), existing.number(), existing.grossTotal());
        } else {
            var command = new CreateInvoiceCommand(order.getCustomerCode(), invoice.getInvoiceDate(), number, "Sales order " + order.getNumber(),
                invoice.getLines().stream().map(l -> invoiceLine(order, l.getOrderLineNo(), l.getQuantity(), l.getUnitPrice())).toList(), SOURCE_MODULE, true); // credit was checked on the order; what was delivered must be billed
            var booked = ownTransaction.run(() -> receivables.createInvoice(command));
            invoice.linkArInvoice(booked.invoiceId(), booked.number(), booked.grossTotal());
        }
        order.invoice(invoice.quantities());
        store.add(invoice);
        store.flush();
        return SalesInvoiceDto.of(invoice);
    }

    /** What an order line is on an invoice or a credit note. */
    static Line invoiceLine(SalesOrder order, int lineNo, BigDecimal quantity, BigDecimal unitPrice) {
        var line = order.line(lineNo);
        return new Line(order.getNumber() + "/" + lineNo + " " + line.getDescription(), line.getIncomeAccountCode(), quantity, unitPrice, line.getTaxCode());
    }
}
