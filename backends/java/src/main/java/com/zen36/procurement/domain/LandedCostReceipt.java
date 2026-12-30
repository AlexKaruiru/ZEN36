package com.zen36.procurement.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** Goods the costs were made for. */
@Entity
@Table(name = "landed_cost_receipts", schema = "proc")
public class LandedCostReceipt {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "landed_cost_id", nullable = false)
    private LandedCost parent;

    @Column(name = "receipt_id", nullable = false)
    private UUID receiptId;

    @Column(name = "receipt_number", nullable = false, length = 20)
    private String receiptNumber;

    @Column(name = "order_number", nullable = false, length = 20)
    private String orderNumber;


    protected LandedCostReceipt() { }

    LandedCostReceipt(LandedCost parent, GoodsReceipt receipt) {
        this.parent = parent;
        receiptId = receipt.getId();
        receiptNumber = receipt.getNumber();
        orderNumber = receipt.getOrderNumber();
    }

    public UUID getId() { return id; }

    public UUID getReceiptId() { return receiptId; }

    public String getReceiptNumber() { return receiptNumber; }

    public String getOrderNumber() { return orderNumber; }
}
