package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.ledger.contracts.TaxCalculator.TaxResult;
import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.UUID;

/** One item on a receipt. */
@Entity
@Table(name = "sale_lines", schema = "pos")
public class PosSaleLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "sale_id", nullable = false)
    private PosSale parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "item_code", nullable = false, length = 30)
    private String itemCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "unit_price", nullable = false, precision = 19, scale = 4)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    @Column(name = "gross", nullable = false, precision = 19, scale = 4)
    private BigDecimal gross = BigDecimal.ZERO;

    @Column(name = "net", nullable = false, precision = 19, scale = 4)
    private BigDecimal net = BigDecimal.ZERO;

    @Column(name = "tax", nullable = false, precision = 19, scale = 4)
    private BigDecimal tax = BigDecimal.ZERO;

    @Column(name = "tax_code", length = 20)
    private String taxCode;

    @Column(name = "output_tax_account_code", length = 20)
    private String outputTaxAccountCode;

    /** What was sold, such as Carton; null: units. */
    @Column(name = "pack", length = 20)
    private String pack;

    /** Units in one of what was sold. */
    @Column(name = "pack_size", nullable = false, precision = 19, scale = 4)
    private BigDecimal packSize = BigDecimal.ONE;

    /** The item's fixed price, when it was sold at another one. */
    @Column(name = "list_price", precision = 19, scale = 4)
    private BigDecimal listPrice;

    /** Taken off by an offer, with tax. */
    @Column(name = "discount", nullable = false, precision = 19, scale = 4)
    private BigDecimal discount = BigDecimal.ZERO;

    @Column(name = "offer_code", length = 20)
    private String offerCode;

    /** As the customer read it that day. */
    @Column(name = "offer_name", length = 60)
    private String offerName;

    protected PosSaleLine() { }

    /** Gross = quantity x tax-inclusive unit price, rounded to cents; all of it net until a tax code splits it. */
    public PosSaleLine(int lineNo, String itemCode, String description, BigDecimal quantity, BigDecimal unitPrice, String pack, BigDecimal packSize, BigDecimal listPrice) {
        if (unfit(itemCode, 30) || unfit(description, 200)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (quantity.signum() <= 0 || !fits(quantity, 4) || !fits(quantity.multiply(packSize), 4) || !PosErrors.isMoney(unitPrice)) {
            throw PosErrors.AMOUNT_INVALID.toException();
        }
        this.lineNo = lineNo;
        this.itemCode = code(itemCode);
        this.description = description.trim();
        this.quantity = quantity;
        this.unitPrice = unitPrice;
        this.pack = pack;
        this.packSize = packSize;
        this.listPrice = listPrice;
        gross = quantity.multiply(unitPrice).setScale(2, RoundingMode.HALF_UP);
        net = gross;
    }

    /** Before the tax is split. */
    public void applyOffer(String code, String name, BigDecimal discount) {
        offerCode = code;
        offerName = name;
        this.discount = discount;
        gross = gross.subtract(discount);
        net = gross;
    }

    public void applyTax(TaxResult result) {
        taxCode = result.taxCode();
        net = result.net();
        tax = result.tax();
        outputTaxAccountCode = result.outputAccountCode();
    }

    PosSaleLine of(PosSale sale) {
        parent = sale;
        return this;
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public String getItemCode() { return itemCode; }

    public String getDescription() { return description; }

    public BigDecimal getQuantity() { return quantity; }

    /** What leaves the stock. */
    public BigDecimal units() { return quantity.multiply(packSize); }

    public String getPack() { return pack; }

    public BigDecimal getPackSize() { return packSize; }

    public BigDecimal getListPrice() { return listPrice; }

    public BigDecimal getDiscount() { return discount; }

    public String getOfferCode() { return offerCode; }

    public String getOfferName() { return offerName; }

    public BigDecimal getUnitPrice() { return unitPrice; }

    public BigDecimal getGross() { return gross; }

    public BigDecimal getNet() { return net; }

    public BigDecimal getTax() { return tax; }

    public String getTaxCode() { return taxCode; }

    public String getOutputTaxAccountCode() { return outputTaxAccountCode; }
}
