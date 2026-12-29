package com.zen36.sales.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What was invoiced of one order line. */
@Entity
@Table(name = "sales_invoice_lines", schema = "sales")
public class SalesInvoiceLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "invoice_id", nullable = false)
    private SalesInvoice parent;

    @Column(name = "order_line_no", nullable = false)
    private int orderLineNo;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    protected SalesInvoiceLine() { }

    SalesInvoiceLine(SalesInvoice parent, LineQuantity q, BigDecimal unitPrice) {
        this.parent = parent;
        orderLineNo = q.lineNo();
        quantity = q.quantity();
        this.unitPrice = unitPrice;
    }

    public UUID getId() { return id; }

    public int getOrderLineNo() { return orderLineNo; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitPrice() { return unitPrice; }
}
