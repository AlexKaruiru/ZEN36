package com.zen36.procurement.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** A cost that is expected, such as sea freight. */
@Entity
@Table(name = "shipment_costs", schema = "proc")
public class ShipmentCost {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "shipment_id", nullable = false)
    private Shipment parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Enumerated(EnumType.STRING)
    @Column(name = "basis", nullable = false, length = 20)
    private CostBasis basis;

    protected ShipmentCost() { }

    ShipmentCost(Shipment parent, int lineNo) {
        this.parent = parent;
        this.lineNo = lineNo;
    }

    void set(Shipment.CostInput c) {
        description = c.description().trim();
        amount = c.amount();
        basis = c.basis();
    }

    public UUID getId() { return id; }

    public int getLineNo() { return lineNo; }

    public String getDescription() { return description; }

    public BigDecimal getAmount() { return amount; }

    public CostBasis getBasis() { return basis; }
}
