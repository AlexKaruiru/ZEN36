package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One priced bill line, in the bill currency; never changes once saved. */
@Entity
@Table(name = "ap_bill_lines", schema = "ledger")
public class ApBillLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ap_bill_id", nullable = false)
    private ApBill parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "expense_account_code", nullable = false, length = 20)
    private String expenseAccountCode;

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

    /** What it counts for in the base currency, when another module booked that before at another rate; null: at the rate of the document. */
    @Column(name = "base_net", precision = 19, scale = 4)
    private BigDecimal baseNet;

    protected ApBillLine() { }

    ApBillLine(ApBill bill, int lineNo, ApBill.LineSpec l) {
        this.parent = bill;
        this.lineNo = lineNo;
        this.description = l.description().trim();
        this.expenseAccountCode = l.expenseAccountCode().trim();
        this.quantity = l.quantity();
        this.unitPrice = l.unitPrice();
        this.taxCode = l.taxCode();
        this.net = l.net();
        this.tax = l.tax();
        this.baseNet = l.baseNet();
    }

    /** Moved from a checked copy to the record that is corrected. */
    ApBillLine of(ApBill other) {
        parent = other;
        return this;
    }

    public int getLineNo() { return lineNo; }
    public String getDescription() { return description; }
    public String getExpenseAccountCode() { return expenseAccountCode; }
    public BigDecimal getQuantity() { return quantity; }
    public BigDecimal getUnitPrice() { return unitPrice; }
    public String getTaxCode() { return taxCode; }
    public BigDecimal getNet() { return net; }
    public BigDecimal getTax() { return tax; }
    public BigDecimal getBaseNet() { return baseNet; }
}
