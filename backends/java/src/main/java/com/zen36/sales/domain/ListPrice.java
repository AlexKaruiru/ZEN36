package com.zen36.sales.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;

/** What one item costs on a price list, from a day on. */
@Entity
@Table(name = "list_prices", schema = "sales")
public class ListPrice extends AuditableEntity {

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "price_list_id", nullable = false)
    private PriceList parent;

    @Column(name = "item_code", nullable = false, length = 30)
    private String itemCode;

    /** 0: for any quantity. */
    @Column(name = "min_quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal minQuantity = BigDecimal.ZERO;

    @Column(name = "effective_from", nullable = false)
    private LocalDate effectiveFrom;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    protected ListPrice() { }

    ListPrice(PriceList parent, String itemCode, BigDecimal minQuantity, LocalDate effectiveFrom, BigDecimal unitPrice) {
        this.parent = parent;
        this.itemCode = itemCode;
        this.minQuantity = minQuantity;
        this.effectiveFrom = effectiveFrom;
        this.unitPrice = unitPrice;
    }

    void correct(BigDecimal price) { unitPrice = price; }

    public String getItemCode() { return itemCode; }

    public BigDecimal getMinQuantity() { return minQuantity; }

    public LocalDate getEffectiveFrom() { return effectiveFrom; }

    public BigDecimal getUnitPrice() { return unitPrice; }
}
