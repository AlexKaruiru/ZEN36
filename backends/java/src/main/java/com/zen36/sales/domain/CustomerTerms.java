package com.zen36.sales.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** What was agreed with a customer: a price list of their own, a discount on every line, or both. */
@Entity
@Table(name = "customer_terms", schema = "sales")
public class CustomerTerms extends AuditableEntity {

    @Column(name = "customer_code", nullable = false, length = 20)
    private String customerCode;

    @Column(name = "price_list_id")
    private UUID priceListId;

    @Column(name = "discount_percent", nullable = false, precision = 5, scale = 2)
    private BigDecimal discountPercent = BigDecimal.ZERO;

    protected CustomerTerms() { }

    public CustomerTerms(String customerCode) { this.customerCode = customerCode; }

    public void set(UUID priceList, BigDecimal discount) {
        LinePrice.checkDiscount(discount);
        priceListId = priceList;
        discountPercent = discount;
    }

    public String getCustomerCode() { return customerCode; }

    public UUID getPriceListId() { return priceListId; }

    public BigDecimal getDiscountPercent() { return discountPercent; }
}
