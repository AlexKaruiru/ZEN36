package com.zen36.sales.domain;

import jakarta.persistence.*;
import java.math.BigDecimal;

/** One line of a sales order, and how much of it was delivered, invoiced and taken back. */
@Entity
@Table(name = "sales_order_lines", schema = "sales")
public class SalesOrderLine extends PricedLine {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "order_id", nullable = false)
    private SalesOrder parent;

    @Column(name = "delivered", nullable = false, precision = 19, scale = 4)
    private BigDecimal delivered = BigDecimal.ZERO;

    @Column(name = "invoiced", nullable = false, precision = 19, scale = 4)
    private BigDecimal invoiced = BigDecimal.ZERO;

    /** Came back before it was invoiced, so it never will be. */
    @Column(name = "returned", nullable = false, precision = 19, scale = 4)
    private BigDecimal returned = BigDecimal.ZERO;

    protected SalesOrderLine() { }

    SalesOrderLine(SalesOrder parent, int lineNo, LinePrice line) {
        super(lineNo, line);
        this.parent = parent;
    }

    /** Moved from a checked copy to the order that is corrected. */
    SalesOrderLine of(SalesOrder other) {
        parent = other;
        return this;
    }

    public boolean isStock() { return getItemCode() != null; }

    public BigDecimal toDeliver() { return getQuantity().subtract(delivered); }

    public BigDecimal toInvoice() { return delivered.subtract(returned).subtract(invoiced); }

    boolean isDone() { return invoiced.add(returned).compareTo(getQuantity()) == 0; }

    void addDelivered(BigDecimal more) { delivered = delivered.add(more); }

    void addInvoiced(BigDecimal more) { invoiced = invoiced.add(more); }

    void addReturned(BigDecimal more) { returned = returned.add(more); }

    public SalesOrder getParent() { return parent; }

    public BigDecimal getDelivered() { return delivered; }

    public BigDecimal getInvoiced() { return invoiced; }

    public BigDecimal getReturned() { return returned; }
}
