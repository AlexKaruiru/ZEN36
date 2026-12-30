package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.ledger.contracts.Receivables.CustomerInfo;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * A sales order (approval per policy "sales.sales_order"). No journal: stock leaves at cost on delivery (Dr cost of sales, Cr inventory) and revenue
 * is booked when what was delivered is invoiced. Prices are in the customer's currency, net of tax.
 */
@Entity
@Table(name = "sales_orders", schema = "sales")
@SQLRestriction("is_deleted = false")
public class SalesOrder extends ApprovableEntity {

    public static final String RECORD_TYPE = "sales.sales_order";
    public static final int MAX_LINES = 200;

    /** What it says, apart from the customer. */
    public record Terms(LocalDate orderDate, LocalDate expectedDate, String warehouseCode, String reference, String notes, List<LinePrice.Input> lines) { }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "customer_code", nullable = false, length = 20)
    private String customerCode;

    @Column(name = "customer_name", nullable = false, length = 200)
    private String customerName;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "order_date", nullable = false)
    private LocalDate orderDate;

    @Column(name = "expected_date")
    private LocalDate expectedDate;

    @Column(name = "warehouse_code", length = 30)
    private String warehouseCode;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "notes", length = 500)
    private String notes;

    /** The quote it was made from. */
    @Column(name = "quote_id")
    private UUID quoteId;

    @Column(name = "quote_number", length = 20)
    private String quoteNumber;

    @Enumerated(EnumType.STRING)
    @Column(name = "state", nullable = false, length = 20)
    private OrderState state = OrderState.Open;

    @Column(name = "net_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal netTotal = BigDecimal.ZERO;

    /** What was wrong with the customer's credit when someone approved the order all the same; null: nothing, or not checked. */
    @Column(name = "credit_exception", length = 300)
    private String creditException;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<SalesOrderLine> lines = new ArrayList<>();

    protected SalesOrder() { }

    public static SalesOrder create(String number, CustomerInfo customer, Terms t, int decimals) {
        if (t.lines().isEmpty() || t.lines().size() > MAX_LINES) {
            throw SalesErrors.LINES_REQUIRED.toException();
        }
        if (t.expectedDate() != null && t.expectedDate().isBefore(t.orderDate())) {
            throw SalesErrors.DATES_INVALID.toException();
        }
        if (longer(clean(t.reference()), 50) || longer(clean(t.notes()), 500)) {
            throw SalesErrors.REFERENCE_TOO_LONG.toException();
        }
        var warehouse = clean(code(t.warehouseCode()));
        if (warehouse == null && t.lines().stream().anyMatch(l -> clean(l.itemCode()) != null)) {
            throw SalesErrors.WAREHOUSE_REQUIRED.toException();
        }
        var order = new SalesOrder();
        order.number = number;
        order.customerCode = customer.code();
        order.customerName = customer.name();
        order.currencyCode = customer.currencyCode();
        order.orderDate = t.orderDate();
        order.expectedDate = t.expectedDate();
        order.warehouseCode = warehouse;
        order.reference = clean(t.reference());
        order.notes = clean(t.notes());
        for (var l : t.lines()) {
            var lineNo = order.lines.size() + 1;
            order.lines.add(new SalesOrderLine(order, lineNo, LinePrice.check(l, lineNo, decimals)));
        }
        order.netTotal = order.lines.stream().map(SalesOrderLine::getNet).reduce(BigDecimal.ZERO, BigDecimal::add);
        return order;
    }

    /** The quote is accepted with this. */
    public void madeFrom(SalesQuote quote, LocalDate today) {
        quote.order(this, today);
        quoteId = quote.getId();
        quoteNumber = quote.getNumber();
    }

    /** Takes over everything but the number and the quote from a freshly checked copy, while this one still waits. flush: the old lines must go before the new ones. */
    public void correct(SalesOrder copy, Runnable flush) {
        checkCanCorrect();
        if (quoteNumber != null && (!copy.customerCode.equals(customerCode) || !copy.currencyCode.equals(currencyCode))) {
            throw SalesErrors.quoteForOther(quoteNumber, customerCode, currencyCode).toException();
        }
        lines.clear();
        flush.run();
        customerCode = copy.customerCode;
        customerName = copy.customerName;
        currencyCode = copy.currencyCode;
        orderDate = copy.orderDate;
        expectedDate = copy.expectedDate;
        warehouseCode = copy.warehouseCode;
        reference = copy.reference;
        notes = copy.notes;
        netTotal = copy.netTotal;
        copy.lines.forEach(l -> lines.add(l.of(this)));
        markEdited();
    }

    /** The approver saw that the customer owes too much or pays too late, and lets the order go on. */
    public void allowCredit(CustomerStanding standing) { creditException = standing.reason(); }

    /** What still has to be invoiced, tax included. A tax code that is no longer in use counts as no tax. rates: percent by tax code. */
    public BigDecimal unbilled(Map<String, BigDecimal> rates, int decimals) {
        return lines.stream().map(l -> {
            var quantity = switch (state) {
                case Open -> l.getQuantity().subtract(l.getReturned()).subtract(l.getInvoiced());
                case Closed -> l.toInvoice();
                case Cancelled -> BigDecimal.ZERO;
            };
            var rate = l.getTaxCode() == null ? BigDecimal.ZERO : rates.getOrDefault(l.getTaxCode(), BigDecimal.ZERO);
            return quantity.multiply(l.getUnitPrice()).multiply(BigDecimal.ONE.add(rate.movePointLeft(2))).setScale(decimals, RoundingMode.HALF_UP);
        }).reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    /** Was it approved after that other, approved order (or is it not approved yet)? Who is first gets the stock. */
    public boolean comesAfter(SalesOrder other) {
        if (other.getId().equals(getId())) {
            return false;
        }
        if (!isApproved() || getVerifiedAt() == null) {
            return true;
        }
        var order = getVerifiedAt().toInstant().compareTo(other.getVerifiedAt().toInstant());
        return order > 0 || order == 0 && number.compareTo(other.number) > 0;
    }

    public boolean isOpen() { return isApproved() && state == OrderState.Open; }

    public SalesOrderLine line(int lineNo) {
        return lines.stream().filter(l -> l.getLineNo() == lineNo).findFirst().orElseThrow(() -> SalesErrors.orderLineNotFound(number, lineNo).toException());
    }

    /** A delivery fits: an open order, existing lines, not more than ordered and not yet delivered. */
    public void checkDeliver(List<LineQuantity> quantities) {
        checkOpen();
        for (var q : quantities) {
            var open = line(q.lineNo()).toDeliver();
            if (q.quantity().signum() <= 0 || q.quantity().compareTo(open) > 0) {
                throw SalesErrors.overDelivery(number, q.lineNo(), open).toException();
            }
        }
    }

    public void deliver(List<LineQuantity> quantities) {
        checkDeliver(quantities);
        quantities.forEach(q -> line(q.lineNo()).addDelivered(q.quantity()));
    }

    /** Never more invoiced than delivered; the price is always the order price. An order closed early is still invoiced for what was delivered. */
    public void checkInvoice(List<LineQuantity> quantities) {
        if (!isApproved() || state == OrderState.Cancelled) {
            throw SalesErrors.orderNotOpen(number).toException();
        }
        for (var q : quantities) {
            var open = line(q.lineNo()).toInvoice();
            if (q.quantity().signum() <= 0 || q.quantity().compareTo(open) > 0) {
                throw SalesErrors.overInvoice(number, q.lineNo(), open).toException();
            }
        }
    }

    /** The order closes itself once every line is fully invoiced or returned. */
    public void invoice(List<LineQuantity> quantities) {
        checkInvoice(quantities);
        quantities.forEach(q -> line(q.lineNo()).addInvoiced(q.quantity()));
        closeWhenDone();
    }

    /** Goods that came back before they were invoiced; the return has checked them. */
    public void takeBack(List<LineQuantity> quantities) {
        quantities.forEach(q -> line(q.lineNo()).addReturned(q.quantity()));
        closeWhenDone();
    }

    private void closeWhenDone() {
        if (state == OrderState.Open && lines.stream().allMatch(SalesOrderLine::isDone)) {
            state = OrderState.Closed;
        }
    }

    /** Closed early: what was not delivered is no longer expected. */
    public void close() {
        checkOpen();
        state = OrderState.Closed;
    }

    public void cancel() {
        checkOpen();
        if (lines.stream().anyMatch(l -> l.getDelivered().signum() > 0)) {
            throw SalesErrors.orderHasDeliveries(number).toException();
        }
        state = OrderState.Cancelled;
    }

    private void checkOpen() {
        if (!isOpen()) {
            throw SalesErrors.orderNotOpen(number).toException();
        }
    }

    public List<SalesOrderLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public String getCustomerCode() { return customerCode; }

    public String getCustomerName() { return customerName; }

    public String getCurrencyCode() { return currencyCode; }

    public LocalDate getOrderDate() { return orderDate; }

    public LocalDate getExpectedDate() { return expectedDate; }

    public String getWarehouseCode() { return warehouseCode; }

    public String getReference() { return reference; }

    public String getNotes() { return notes; }

    public UUID getQuoteId() { return quoteId; }

    public String getQuoteNumber() { return quoteNumber; }

    public OrderState getState() { return state; }

    public String getCreditException() { return creditException; }

    public BigDecimal getNetTotal() { return netTotal; }
}
