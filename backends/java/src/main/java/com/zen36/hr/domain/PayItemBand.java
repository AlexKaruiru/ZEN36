package com.zen36.hr.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** Taxes the part of the basis from its amount up to the next band's start. */
@Entity
@Table(name = "pay_item_bands", schema = "hr")
public class PayItemBand {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "rate_id", nullable = false)
    private PayItemRate parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "from_amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal fromAmount = BigDecimal.ZERO;

    @Column(name = "rate", nullable = false, precision = 9, scale = 4)
    private BigDecimal rate = BigDecimal.ZERO;

    protected PayItemBand() { }

    PayItemBand(PayItemRate rate, int lineNo, PayItemRate.Band band) {
        parent = rate;
        this.lineNo = lineNo;
        fromAmount = band.from();
        this.rate = band.rate();
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public BigDecimal getFromAmount() { return fromAmount; }

    public BigDecimal getRate() { return rate; }
}
