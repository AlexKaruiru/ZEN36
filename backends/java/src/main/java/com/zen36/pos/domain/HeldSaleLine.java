package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One item of a held sale. */
@Entity
@Table(name = "held_sale_lines", schema = "pos")
public class HeldSaleLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "held_sale_id", nullable = false)
    private HeldSale parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "item_code", nullable = false, length = 30)
    private String itemCode;

    /** Null: units. */
    @Column(name = "pack", length = 20)
    private String pack;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 4)
    private BigDecimal unitPrice;

    @Column(name = "tax_code", length = 20)
    private String taxCode;

    /** The cashier chose this price or tax over the item's fixed one; otherwise the price of the day it is recalled counts. */
    @Column(name = "price_changed", nullable = false)
    private boolean priceChanged;

    protected HeldSaleLine() { }

    public HeldSaleLine(int lineNo, String itemCode, String pack, BigDecimal quantity, BigDecimal unitPrice, String taxCode, boolean priceChanged) {
        if (unfit(itemCode, 30) || longer(clean(pack), 20) || longer(clean(taxCode), 20)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (quantity.signum() <= 0 || !fits(quantity, 4) || !PosErrors.isMoney(unitPrice)) {
            throw PosErrors.AMOUNT_INVALID.toException();
        }
        this.lineNo = lineNo;
        this.itemCode = code(itemCode);
        this.pack = clean(pack);
        this.quantity = quantity;
        this.unitPrice = unitPrice;
        this.taxCode = clean(taxCode) == null ? null : code(taxCode);
        this.priceChanged = priceChanged;
    }

    HeldSaleLine of(HeldSale held) {
        parent = held;
        return this;
    }

    public String getItemCode() { return itemCode; }

    public String getPack() { return pack; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitPrice() { return unitPrice; }

    public String getTaxCode() { return taxCode; }

    public boolean isPriceChanged() { return priceChanged; }
}
