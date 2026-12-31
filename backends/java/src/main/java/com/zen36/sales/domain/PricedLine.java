package com.zen36.sales.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What a line of a quote and a line of an order have in common. */
@MappedSuperclass
public abstract class PricedLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "item_code", length = 30)
    private String itemCode;

    @Column(name = "income_account_code", nullable = false, length = 20)
    private String incomeAccountCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    /** Before the discount. */
    @Column(name = "base_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal basePrice = BigDecimal.ZERO;

    @Column(name = "discount_percent", nullable = false, precision = 5, scale = 2)
    private BigDecimal discountPercent = BigDecimal.ZERO;

    /** What is paid for one: the price less the discount and the offer. */
    @Column(name = "unit_price", nullable = false, precision = 19, scale = 6)
    private BigDecimal unitPrice = BigDecimal.ZERO;

    /** What the customer pays by price list and terms on the day of the order, for the approver to compare; null: no price is kept for it. */
    @Column(name = "agreed_price", precision = 19, scale = 6)
    private BigDecimal agreedPrice;

    /** The offer in the unit price. */
    @Column(name = "offer_code", length = 20)
    private String offerCode;

    /** As the customer read it that day. */
    @Column(name = "offer_name", length = 60)
    private String offerName;

    @Column(name = "tax_code", length = 20)
    private String taxCode;

    @Column(name = "net", nullable = false, precision = 19, scale = 4)
    private BigDecimal net = BigDecimal.ZERO;

    protected PricedLine() { }

    protected PricedLine(int lineNo, LinePrice l) {
        this.lineNo = lineNo;
        itemCode = l.itemCode();
        incomeAccountCode = l.incomeAccountCode();
        description = l.description();
        quantity = l.quantity();
        basePrice = l.basePrice();
        discountPercent = l.discountPercent();
        unitPrice = l.unitPrice();
        agreedPrice = l.agreedPrice();
        taxCode = l.taxCode();
        net = l.net();
        if (l.offer() != null) {
            offerCode = l.offer().code();
            offerName = l.offer().name();
        }
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public String getItemCode() { return itemCode; }

    public String getIncomeAccountCode() { return incomeAccountCode; }

    public String getDescription() { return description; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getBasePrice() { return basePrice; }

    public BigDecimal getDiscountPercent() { return discountPercent; }

    public BigDecimal getUnitPrice() { return unitPrice; }

    public BigDecimal getAgreedPrice() { return agreedPrice; }

    public String getOfferCode() { return offerCode; }

    public String getOfferName() { return offerName; }

    public String getTaxCode() { return taxCode; }

    public BigDecimal getNet() { return net; }
}
