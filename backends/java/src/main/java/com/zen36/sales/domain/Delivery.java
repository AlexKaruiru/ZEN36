package com.zen36.sales.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.PostableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * Goods (and services) delivered against an approved sales order (approval per policy "sales.delivery"). When approved, stock lines leave inventory
 * at cost (Dr cost of sales, Cr inventory); service lines only count as delivered, so they can be invoiced. One open delivery per order.
 */
@Entity
@Table(name = "deliveries", schema = "sales")
@SQLRestriction("is_deleted = false")
public class Delivery extends PostableEntity {

    public static final String RECORD_TYPE = "sales.delivery";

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
    private List<DeliveryLine> lines = new ArrayList<>();

    protected Delivery() { }

    public static Delivery create(String number, SalesOrder order, LocalDate date, String notes, List<LineQuantity> quantities) {
        var checked = LineQuantity.checked(quantities);
        if (longer(clean(notes), 500)) {
            throw SalesErrors.REFERENCE_TOO_LONG.toException();
        }
        if (date.isBefore(order.getOrderDate())) {
            throw SalesErrors.DATES_INVALID.toException();
        }
        order.checkDeliver(checked);
        var delivery = new Delivery();
        delivery.number = number;
        delivery.orderId = order.getId();
        delivery.orderNumber = order.getNumber();
        delivery.date = date;
        delivery.warehouseCode = order.getWarehouseCode();
        delivery.notes = clean(notes);
        for (var q : checked) {
            if (!fits(q.quantity(), 4)) {
                throw SalesErrors.lineInvalid(q.lineNo()).toException();
            }
            delivery.lines.add(new DeliveryLine(delivery, order.line(q.lineNo()), q.quantity()));
        }
        return delivery;
    }

    public String sourceKey() { return sourceKey("sales:dn:"); }

    public List<LineQuantity> quantities() { return lines.stream().map(l -> new LineQuantity(l.getOrderLineNo(), l.getQuantity())).toList(); }

    public List<DeliveryLine> getLines() { return lines; }

    public String getNumber() { return number; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public LocalDate getDate() { return date; }

    public String getWarehouseCode() { return warehouseCode; }

    public String getNotes() { return notes; }
}
