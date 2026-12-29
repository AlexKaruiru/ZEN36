package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One priced invoice line, in the invoice currency; never changes once saved. */
@Entity
@Table(name = "ar_invoice_lines", schema = "ledger")
public class ArInvoiceLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ar_invoice_id", nullable = false)
    private ArInvoice parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "income_account_code", nullable = false, length = 20)
    private String incomeAccountCode;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 4)
    private BigDecimal unitPrice;

    @Column(name = "tax_code", length = 20)
    private String taxCode;

    @Column(name = "net", nullable = false, precision = 19, scale = 4)
    private BigDecimal net;

    @Column(name = "tax", nullable = false, precision = 19, scale = 4)
    private BigDecimal tax;

    protected ArInvoiceLine() { }

    ArInvoiceLine(ArInvoice invoice, int lineNo, ArInvoice.LineSpec l) {
        this.parent = invoice;
        this.lineNo = lineNo;
        this.description = l.description().trim();
        this.incomeAccountCode = l.incomeAccountCode().trim();
        this.quantity = l.quantity();
        this.unitPrice = l.unitPrice();
        this.taxCode = l.taxCode();
        this.net = l.net();
        this.tax = l.tax();
    }

    /** Moved from a checked copy to the record that is corrected. */
    ArInvoiceLine of(ArInvoice other) {
        parent = other;
        return this;
    }

    public int getLineNo() { return lineNo; }
    public String getDescription() { return description; }
    public String getIncomeAccountCode() { return incomeAccountCode; }
    public BigDecimal getQuantity() { return quantity; }
    public BigDecimal getUnitPrice() { return unitPrice; }
    public String getTaxCode() { return taxCode; }
    public BigDecimal getNet() { return net; }
    public BigDecimal getTax() { return tax; }
}
