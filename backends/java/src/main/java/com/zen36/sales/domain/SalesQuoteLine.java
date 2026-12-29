package com.zen36.sales.domain;

import jakarta.persistence.*;
import java.math.BigDecimal;

/** One line of a quote. */
@Entity
@Table(name = "sales_quote_lines", schema = "sales")
public class SalesQuoteLine extends PricedLine {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "quote_id", nullable = false)
    private SalesQuote parent;

    @Column(name = "tax", nullable = false, precision = 19, scale = 4)
    private BigDecimal tax = BigDecimal.ZERO;

    protected SalesQuoteLine() { }

    SalesQuoteLine(SalesQuote parent, int lineNo, LinePrice line) {
        super(lineNo, line);
        this.parent = parent;
    }

    /** Moved from a checked copy to the quote that is corrected. */
    SalesQuoteLine of(SalesQuote other) {
        parent = other;
        return this;
    }

    void setTax(BigDecimal amount) { tax = amount; }

    public BigDecimal getTax() { return tax; }
}
