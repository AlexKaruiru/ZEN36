package com.zen36.procurement.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What goes back of one order line. */
@Entity
@Table(name = "purchase_return_lines", schema = "proc")
public class PurchaseReturnLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "return_id", nullable = false)
    private PurchaseReturn parent;

    @Column(name = "order_line_no", nullable = false)
    private int orderLineNo;

    @Column(name = "item_code", length = 30)
    private String itemCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    protected PurchaseReturnLine() { }

    PurchaseReturnLine(PurchaseReturn parent, PurchaseOrderLine line, BigDecimal quantity) {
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
