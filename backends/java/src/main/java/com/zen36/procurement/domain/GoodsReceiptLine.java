package com.zen36.procurement.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What was received of one order line. */
@Entity
@Table(name = "goods_receipt_lines", schema = "proc")
public class GoodsReceiptLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "receipt_id", nullable = false)
    private GoodsReceipt parent;

    @Column(name = "order_line_no", nullable = false)
    private int orderLineNo;

    @Column(name = "item_code", length = 30)
    private String itemCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    /** The order price: stock is valued at it (base currency only, for now). */
    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    protected GoodsReceiptLine() { }

    GoodsReceiptLine(GoodsReceipt parent, PurchaseOrderLine line, BigDecimal quantity) {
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
