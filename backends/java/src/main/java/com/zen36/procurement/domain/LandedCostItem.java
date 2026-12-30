package com.zen36.procurement.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One item of the receipts and its share of the costs. */
@Entity
@Table(name = "landed_cost_items", schema = "proc")
public class LandedCostItem {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "landed_cost_id", nullable = false)
    private LandedCost parent;

    @Column(name = "item_code", nullable = false, length = 30)
    private String itemCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    @Column(name = "value", nullable = false, precision = 19, scale = 4)
    private BigDecimal value;

    @Column(name = "unit_weight", precision = 19, scale = 6)
    private BigDecimal unitWeight;

    @Column(name = "share", nullable = false, precision = 19, scale = 4)
    private BigDecimal share;


    protected LandedCostItem() { }

    LandedCostItem(LandedCost parent, LandedCost.LandedGoods goods, BigDecimal share) {
        this.parent = parent;
        itemCode = goods.itemCode();
        description = goods.description();
        quantity = goods.quantity();
        value = goods.value();
        unitWeight = goods.unitWeight();
        this.share = share;
    }

    public UUID getId() { return id; }

    public String getItemCode() { return itemCode; }

    public String getDescription() { return description; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getValue() { return value; }

    public BigDecimal getUnitWeight() { return unitWeight; }

    public BigDecimal getShare() { return share; }
}
