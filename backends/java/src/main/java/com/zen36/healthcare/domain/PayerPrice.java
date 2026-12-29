package com.zen36.healthcare.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** A payer's own rate for a service, or that the payer does not cover it. */
@Entity
@Table(name = "payer_prices", schema = "hms")
public class PayerPrice {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "service_id", nullable = false)
    private MedicalService parent;

    @Column(name = "payer_code", nullable = false, length = 20)
    private String payerCode;

    @Column(name = "price", precision = 19, scale = 2)
    private BigDecimal price;

    @Column(name = "excluded", nullable = false)
    private boolean excluded;

    protected PayerPrice() { }

    PayerPrice(MedicalService parent, String payerCode) {
        this.parent = parent;
        this.payerCode = payerCode;
    }

    void set(BigDecimal newPrice, boolean notCovered) {
        price = newPrice;
        excluded = notCovered;
    }

    public UUID getId() { return id; }

    public String getPayerCode() { return payerCode; }

    public BigDecimal getPrice() { return price; }

    public boolean isExcluded() { return excluded; }
}
