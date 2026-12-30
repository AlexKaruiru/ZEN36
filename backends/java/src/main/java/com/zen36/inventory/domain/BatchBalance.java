package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** On hand of one batch in one warehouse. All batches of an item there together are its StockBalance, which has the value. */
@Entity
@Table(name = "batch_balances", schema = "inv")
public class BatchBalance {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "batch_id", nullable = false)
    private UUID batchId;

    @Column(name = "item_id", nullable = false)
    private UUID itemId;

    @Column(name = "warehouse_id", nullable = false)
    private UUID warehouseId;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    protected BatchBalance() { }

    BatchBalance(StockBatch batch, UUID warehouseId) {
        batchId = batch.getId();
        itemId = batch.getItemId();
        this.warehouseId = warehouseId;
    }

    void move(BigDecimal moved) { quantity = quantity.add(moved); }

    public UUID getBatchId() { return batchId; }

    public UUID getWarehouseId() { return warehouseId; }

    public BigDecimal getQuantity() { return quantity; }
}
