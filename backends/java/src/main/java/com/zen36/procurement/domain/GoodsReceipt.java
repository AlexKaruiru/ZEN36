package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.PostableEntity;
import com.zen36.inventory.contracts.StockMovements.ReceivedBatch;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * Goods (and services) received against an approved purchase order (approval per policy "proc.goods_receipt"). When approved, stock lines go to
 * inventory (Dr inventory, Cr goods received not invoiced); service lines only count as received, for the 3-way match. One open receipt per order.
 */
@Entity
@Table(name = "goods_receipts", schema = "proc")
@SQLRestriction("is_deleted = false")
public class GoodsReceipt extends PostableEntity {

    public static final String RECORD_TYPE = "proc.goods_receipt";

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "order_id", nullable = false)
    private UUID orderId;

    @Column(name = "order_number", nullable = false, length = 20)
    private String orderNumber;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "warehouse_code", length = 30)
    private String warehouseCode;

    @Column(name = "notes", length = 500)
    private String notes;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("orderLineNo")
    private List<GoodsReceiptLine> lines = new ArrayList<>();

    /** Base units per 1 unit of the order's currency on the day of the receipt; null for the base currency, or not posted yet. */
    @Column(name = "exchange_rate", precision = 18, scale = 8)
    private BigDecimal exchangeRate;

    @Column(name = "rate_date")
    private LocalDate rateDate;

    /** The file they came with ({@link Shipment}), for goods from abroad. */
    @Column(name = "shipment_id")
    private UUID shipmentId;

    @Column(name = "shipment_number", length = 20)
    private String shipmentNumber;

    protected GoodsReceipt() { }

    /** batches: by order line number, for items kept in batches; Inventory checks them. */
    public static GoodsReceipt create(String number, PurchaseOrder order, LocalDate date, String notes, List<LineQuantity> quantities, Map<Integer, List<ReceivedBatch>> batches) {
        var checked = LineQuantity.checked(quantities);
        if (longer(clean(notes), 500)) {
            throw ProcErrors.REFERENCE_TOO_LONG.toException();
        }
        if (date.isBefore(order.getOrderDate())) {
            throw ProcErrors.DATES_INVALID.toException();
        }
        order.checkReceive(checked);
        var receipt = new GoodsReceipt();
        receipt.number = number;
        receipt.orderId = order.getId();
        receipt.orderNumber = order.getNumber();
        receipt.date = date;
        receipt.warehouseCode = order.getWarehouseCode();
        receipt.notes = clean(notes);
        for (var q : checked) {
            var line = order.line(q.lineNo());
            var its = batches.getOrDefault(q.lineNo(), List.of());
            if (!fits(q.quantity(), 4) || !its.isEmpty() && line.getItemCode() == null) { // a service has no batches
                throw ProcErrors.lineInvalid(q.lineNo()).toException();
            }
            receipt.lines.add(new GoodsReceiptLine(receipt, line, q.quantity(), its));
        }
        return receipt;
    }

    public void comesWith(Shipment shipment, PurchaseOrder order) {
        shipment.checkReceive(order);
        shipmentId = shipment.getId();
        shipmentNumber = shipment.getNumber();
    }

    public boolean hasStock() { return lines.stream().anyMatch(l -> l.getItemCode() != null); }

    /** Before posting; the day's rate may have been corrected since an attempt that was refused. */
    public void setRate(BigDecimal rate, LocalDate day) {
        exchangeRate = rate;
        rateDate = day;
    }

    /** What one unit costs in stock, in the base currency. */
    public BigDecimal unitCost(GoodsReceiptLine line) {
        return exchangeRate == null ? line.getUnitPrice() : line.getUnitPrice().multiply(exchangeRate).setScale(6, RoundingMode.HALF_UP);
    }

    /** What these quantities were booked at in stock, by order line, in the base currency. Empty when the order is not foreign; services are left out. */
    public Map<Integer, BigDecimal> foreignValues(List<LineQuantity> quantities, int decimals) {
        var values = new HashMap<Integer, BigDecimal>();
        for (var q : quantities) {
            lines.stream().filter(l -> exchangeRate != null && l.getItemCode() != null && l.getOrderLineNo() == q.lineNo())
                .forEach(l -> values.put(q.lineNo(), q.quantity().multiply(unitCost(l)).setScale(decimals, RoundingMode.HALF_UP)));
        }
        return values;
    }

    public String sourceKey() { return sourceKey("proc:grn:"); }

    public List<LineQuantity> quantities() { return lines.stream().map(l -> new LineQuantity(l.getOrderLineNo(), l.getQuantity())).toList(); }

    public List<GoodsReceiptLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public LocalDate getDate() { return date; }

    public String getWarehouseCode() { return warehouseCode; }

    public String getNotes() { return notes; }

    public BigDecimal getExchangeRate() { return exchangeRate; }

    public LocalDate getRateDate() { return rateDate; }

    public UUID getShipmentId() { return shipmentId; }

    public String getShipmentNumber() { return shipmentNumber; }
}
