package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One cost, such as sea freight. */
@Entity
@Table(name = "landed_cost_lines", schema = "proc")
public class LandedCostLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "landed_cost_id", nullable = false)
    private LandedCost parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Enumerated(EnumType.STRING)
    @Column(name = "basis", nullable = false, length = 20)
    private CostBasis basis;

    /** Only for this item; null: shared over all. */
    @Column(name = "item_code", length = 30)
    private String itemCode;


    protected LandedCostLine() { }

    LandedCostLine(LandedCost parent, int lineNo, LandedCost.CostInput cost) {
        this.parent = parent;
        this.lineNo = lineNo;
        description = cost.description().trim();
        amount = cost.amount();
        basis = cost.basis();
        itemCode = clean(cost.itemCode()) == null ? null : code(cost.itemCode());
    }

    public UUID getId() { return id; }

    public String getDescription() { return description; }

    public BigDecimal getAmount() { return amount; }

    public CostBasis getBasis() { return basis; }

    public String getItemCode() { return itemCode; }
}
