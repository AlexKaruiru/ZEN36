package com.zen36.procurement.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What was invoiced of one order line. */
@Entity
@Table(name = "supplier_invoice_lines", schema = "proc")
public class SupplierInvoiceLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "invoice_id", nullable = false)
    private SupplierInvoice parent;

    @Column(name = "order_line_no", nullable = false)
    private int orderLineNo;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    protected SupplierInvoiceLine() { }

    SupplierInvoiceLine(SupplierInvoice parent, LineQuantity q) {
        this.parent = parent;
        orderLineNo = q.lineNo();
        quantity = q.quantity();
        unitPrice = q.unitPrice();
    }

    public UUID getId() { return id; }

    public int getOrderLineNo() { return orderLineNo; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitPrice() { return unitPrice; }
}
