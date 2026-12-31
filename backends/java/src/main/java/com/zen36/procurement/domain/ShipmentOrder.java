package com.zen36.procurement.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** A purchase order whose goods it brings. */
@Entity
@Table(name = "shipment_orders", schema = "proc")
public class ShipmentOrder {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "shipment_id", nullable = false)
    private Shipment parent;

    @Column(name = "order_id", nullable = false)
    private UUID orderId;

    @Column(name = "order_number", nullable = false, length = 20)
    private String orderNumber;

    @Column(name = "supplier_name", nullable = false, length = 200)
    private String supplierName;

    protected ShipmentOrder() { }

    ShipmentOrder(Shipment parent, PurchaseOrder order) {
        this.parent = parent;
        orderId = order.getId();
        orderNumber = order.getNumber();
        supplierName = order.getSupplierName();
    }

    public UUID getId() { return id; }

    public UUID getOrderId() { return orderId; }

    public String getOrderNumber() { return orderNumber; }

    public String getSupplierName() { return supplierName; }
}
