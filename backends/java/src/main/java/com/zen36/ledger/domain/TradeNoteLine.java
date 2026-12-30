package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One priced line of a credit or debit note, in the party's currency. accountCode: the income, expense or asset that is taken back. */
@Entity
@Table(name = "trade_note_lines", schema = "ledger")
public class TradeNoteLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "trade_note_id", nullable = false)
    private TradeNote parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "account_code", nullable = false, length = 20)
    private String accountCode;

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

    protected TradeNoteLine() { }

    TradeNoteLine(TradeNote note, int lineNo, TradeNote.LineSpec l) {
        this.parent = note;
        this.lineNo = lineNo;
        this.description = l.description().trim();
        this.accountCode = l.accountCode().trim();
        this.quantity = l.quantity();
        this.unitPrice = l.unitPrice();
        this.taxCode = l.taxCode();
        this.net = l.net();
        this.tax = l.tax();
        this.baseNet = l.baseNet();
    }

    /** Moved from a checked copy to the record that is corrected. */
    TradeNoteLine of(TradeNote other) {
        parent = other;
        return this;
    }

    public int getLineNo() { return lineNo; }
    public String getDescription() { return description; }
    public String getAccountCode() { return accountCode; }
    public BigDecimal getQuantity() { return quantity; }
    public BigDecimal getUnitPrice() { return unitPrice; }
    public String getTaxCode() { return taxCode; }
    public BigDecimal getNet() { return net; }
    public BigDecimal getTax() { return tax; }
    public BigDecimal getBaseNet() { return baseNet; }
}
