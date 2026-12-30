package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** One batch in or out of one warehouse. Written once, never changed: this is what a recall reads. */
@Entity
@Table(name = "batch_moves", schema = "inv")
public class BatchMove {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "document_id", nullable = false)
    private UUID documentId;

    @Column(name = "batch_id", nullable = false)
    private UUID batchId;

    @Column(name = "item_id", nullable = false)
    private UUID itemId;

    @Column(name = "warehouse_id", nullable = false)
    private UUID warehouseId;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    /** Signed: positive in, negative out. */
    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    protected BatchMove() { }

    BatchMove(StockDocument document, StockBatch batch, UUID warehouseId, BigDecimal quantity) {
        documentId = document.getId();
        batchId = batch.getId();
        itemId = batch.getItemId();
        this.warehouseId = warehouseId;
        date = document.getDate();
        this.quantity = quantity;
    }
}
