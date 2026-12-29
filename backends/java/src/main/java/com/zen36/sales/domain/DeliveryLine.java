package com.zen36.sales.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What was delivered of one order line. */
@Entity
@Table(name = "delivery_lines", schema = "sales")
public class DeliveryLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "delivery_id", nullable = false)
    private Delivery parent;

    @Column(name = "order_line_no", nullable = false)
    private int orderLineNo;

    @Column(name = "item_code", length = 30)
    private String itemCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    /** The order price in the customer's currency, for reference; stock leaves at inventory cost. */
    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    protected DeliveryLine() { }

    DeliveryLine(Delivery parent, SalesOrderLine line, BigDecimal quantity) {
        this.parent = parent;
        orderLineNo = line.getLineNo();
        itemCode = line.getItemCode();
        description = line.getDescription();
        this.quantity = quantity;
        unitPrice = line.getUnitPrice();
    }

    public UUID getId() { return id; }

    public int getOrderLineNo() { return orderLineNo; }

    public String getItemCode() { return itemCode; }

    public String getDescription() { return description; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitPrice() { return unitPrice; }
}
