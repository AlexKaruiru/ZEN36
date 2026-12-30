package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.PostableEntity;
import com.zen36.inventory.contracts.StockMovements.ReceivedBatch;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.ArrayList;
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

    public String sourceKey() { return sourceKey("proc:grn:"); }

    public List<LineQuantity> quantities() { return lines.stream().map(l -> new LineQuantity(l.getOrderLineNo(), l.getQuantity())).toList(); }

    public List<GoodsReceiptLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public LocalDate getDate() { return date; }

    public String getWarehouseCode() { return warehouseCode; }

    public String getNotes() { return notes; }
}
