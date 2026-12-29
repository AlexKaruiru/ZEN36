package com.zen36.sales.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What comes back of one order line. toStock: false for goods that cannot be sold again; they are credited, but their cost stays spent. */
@Entity
@Table(name = "sales_return_lines", schema = "sales")
public class SalesReturnLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "return_id", nullable = false)
    private SalesReturn parent;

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

    @Column(name = "to_stock", nullable = false)
    private boolean toStock;

    protected SalesReturnLine() { }

    SalesReturnLine(SalesReturn parent, SalesOrderLine line, LineQuantity q) {
        this.parent = parent;
        orderLineNo = line.getLineNo();
        itemCode = line.getItemCode();
        description = line.getDescription();
        quantity = q.quantity();
        unitPrice = line.getUnitPrice();
        toStock = q.toStock() && line.isStock();
    }

    public UUID getId() { return id; }

    public int getOrderLineNo() { return orderLineNo; }

    public String getItemCode() { return itemCode; }

    public String getDescription() { return description; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitPrice() { return unitPrice; }

    public boolean isToStock() { return toStock; }
}
