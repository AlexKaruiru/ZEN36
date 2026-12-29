package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** A fee charged, after bursaries (0 when they cover it all). */
@Entity
@Table(name = "fee_billing_items", schema = "edu")
public class FeeBillingItem {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "billing_id", nullable = false)
    private FeeBilling parent;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    /** After bursaries (0 when fully covered). */
    @Column(name = "charged", nullable = false, precision = 19, scale = 2)
    private BigDecimal charged = BigDecimal.ZERO;

    protected FeeBillingItem() { }

    FeeBillingItem(FeeBilling parent, FeeCalculator.Line line) {
        this.parent = parent;
        this.description = line.description();
        this.charged = line.charged();
    }

    public UUID getId() { return id; }

    public String getDescription() { return description; }

    public BigDecimal getCharged() { return charged; }
}
