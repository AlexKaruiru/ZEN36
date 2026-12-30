package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.ledger.contracts.Payables.SupplierInfo;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import org.hibernate.annotations.SQLRestriction;

/**
 * A purchase order (approval per policy "proc.purchase_order"). No journal: money moves only when goods are received (stock lines, into inventory)
 * and when the supplier invoice is matched (into payables). Prices are in the supplier's currency, net of tax.
 */
@Entity
@Table(name = "purchase_orders", schema = "proc")
@SQLRestriction("is_deleted = false")
public class PurchaseOrder extends ApprovableEntity {

    public static final String RECORD_TYPE = "proc.purchase_order";
    public static final int MAX_LINES = 200;

    /** itemCode: a stock line, received into inventory; expenseAccountCode: a service line. One of the two. */
    public record LineInput(String itemCode, String expenseAccountCode, String description, BigDecimal quantity, BigDecimal unitPrice, String taxCode) { }

    /** What it says, apart from the supplier. */
    public record Terms(LocalDate orderDate, LocalDate expectedDate, String warehouseCode, String reference, String notes, List<LineInput> lines) { }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "supplier_code", nullable = false, length = 20)
    private String supplierCode;

    @Column(name = "supplier_name", nullable = false, length = 200)
    private String supplierName;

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

    @Enumerated(EnumType.STRING)
    @Column(name = "state", nullable = false, length = 20)
    private OrderState state = OrderState.Open;

    @Column(name = "net_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal netTotal = BigDecimal.ZERO;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<PurchaseOrderLine> lines = new ArrayList<>();

    protected PurchaseOrder() { }

    public static PurchaseOrder create(String number, SupplierInfo supplier, Terms t, int decimals) {
        if (t.lines().isEmpty() || t.lines().size() > MAX_LINES) {
            throw ProcErrors.LINES_REQUIRED.toException();
        }
        if (t.expectedDate() != null && t.expectedDate().isBefore(t.orderDate())) {
            throw ProcErrors.DATES_INVALID.toException();
        }
        if (longer(clean(t.reference()), 50) || longer(clean(t.notes()), 500)) {
            throw ProcErrors.REFERENCE_TOO_LONG.toException();
        }
        var warehouse = clean(code(t.warehouseCode()));
        if (warehouse == null && t.lines().stream().anyMatch(l -> clean(l.itemCode()) != null)) {
            throw ProcErrors.WAREHOUSE_REQUIRED.toException();
        }
        var order = new PurchaseOrder();
        order.number = number;
        order.supplierCode = supplier.code();
        order.supplierName = supplier.name();
        order.currencyCode = supplier.currencyCode();
        order.orderDate = t.orderDate();
        order.expectedDate = t.expectedDate();
        order.warehouseCode = warehouse;
        order.reference = clean(t.reference());
        order.notes = clean(t.notes());
        for (var l : t.lines()) {
            order.lines.add(PurchaseOrderLine.create(order, order.lines.size() + 1, l, decimals));
        }
        order.netTotal = order.lines.stream().map(PurchaseOrderLine::getNet).reduce(BigDecimal.ZERO, BigDecimal::add);
        return order;
    }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits. flush: the old lines must go before the new ones. */
    public void correct(PurchaseOrder copy, Runnable flush) {
        checkCanCorrect();
        lines.clear();
        flush.run();
        supplierCode = copy.supplierCode;
        supplierName = copy.supplierName;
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

    public boolean isOpen() { return isApproved() && state == OrderState.Open; }

    public PurchaseOrderLine line(int lineNo) {
        return lines.stream().filter(l -> l.getLineNo() == lineNo).findFirst().orElseThrow(() -> ProcErrors.orderLineNotFound(number, lineNo).toException());
    }

    /** A receipt fits: an open order, existing lines, not more than ordered and not yet received. */
    public void checkReceive(List<LineQuantity> quantities) {
        checkOpen();
        for (var q : quantities) {
            var open = line(q.lineNo()).toReceive();
            if (q.quantity().signum() <= 0 || q.quantity().compareTo(open) > 0) {
                throw ProcErrors.overReceipt(number, q.lineNo(), open).toException();
            }
        }
    }

    /** values: by line, what the goods were booked at in stock; for foreign currency only. */
    public void receive(List<LineQuantity> quantities, Map<Integer, BigDecimal> values) {
        checkReceive(quantities);
        quantities.forEach(q -> line(q.lineNo()).addReceived(q.quantity(), values.getOrDefault(q.lineNo(), BigDecimal.ZERO)));
    }

    /** 3-way match: never more invoiced than received, at the order price. An order closed early is still invoiced for what was received. */
    public void checkInvoice(List<LineQuantity> quantities) {
        if (!isApproved() || state == OrderState.Cancelled) {
            throw ProcErrors.orderNotOpen(number).toException();
        }
        for (var q : quantities) {
            var line = line(q.lineNo());
            if (q.quantity().signum() <= 0 || q.quantity().compareTo(line.toInvoice()) > 0) {
                throw ProcErrors.overInvoice(number, q.lineNo(), line.toInvoice()).toException();
            }
            if (q.unitPrice().compareTo(line.getUnitPrice()) != 0) {
                throw ProcErrors.priceMismatch(number, q.lineNo(), line.getUnitPrice()).toException();
            }
        }
    }

    /** The order closes itself once every line is fully invoiced. */
    public void invoice(List<LineQuantity> quantities, int decimals) {
        checkInvoice(quantities);
        quantities.forEach(q -> line(q.lineNo()).addInvoiced(q.quantity(), decimals));
        closeWhenDone();
    }

    /** Goods that went back before they were invoiced; the return has checked them. values: by line, what left the stock; for foreign currency only. */
    public void sendBack(List<LineQuantity> quantities, Map<Integer, BigDecimal> values) {
        quantities.forEach(q -> line(q.lineNo()).addReturned(q.quantity(), values.getOrDefault(q.lineNo(), BigDecimal.ZERO)));
        closeWhenDone();
    }

    private void closeWhenDone() {
        if (state == OrderState.Open && lines.stream().allMatch(PurchaseOrderLine::isDone)) {
            state = OrderState.Closed;
        }
    }

    /** Closed early: what was not received is no longer expected. */
    public void close() {
        checkOpen();
        state = OrderState.Closed;
    }

    public void cancel() {
        checkOpen();
        if (lines.stream().anyMatch(l -> l.getReceived().signum() > 0)) {
            throw ProcErrors.orderHasReceipts(number).toException();
        }
        state = OrderState.Cancelled;
    }

    private void checkOpen() {
        if (!isOpen()) {
            throw ProcErrors.orderNotOpen(number).toException();
        }
    }

    public List<PurchaseOrderLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public String getSupplierCode() { return supplierCode; }

    public String getSupplierName() { return supplierName; }

    public String getCurrencyCode() { return currencyCode; }

    public LocalDate getOrderDate() { return orderDate; }

    public LocalDate getExpectedDate() { return expectedDate; }

    public String getWarehouseCode() { return warehouseCode; }

    public String getReference() { return reference; }

    public String getNotes() { return notes; }

    public OrderState getState() { return state; }

    public BigDecimal getNetTotal() { return netTotal; }
}
