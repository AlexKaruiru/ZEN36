package com.zen36.procurement.domain;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.inventory.contracts.StockMovements.ReceivedBatch;
import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** One batch of what was received of an order line. */
@Entity
@Table(name = "goods_receipt_batches", schema = "proc")
public class GoodsReceiptBatch {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "line_id", nullable = false)
    private GoodsReceiptLine line;

    @Column(name = "code", nullable = false, length = 50)
    private String code;

    /** Last day it may be used or sold; null: it does not expire. */
    @Column(name = "expiry_date")
    private LocalDate expiryDate;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    protected GoodsReceiptBatch() { }

    GoodsReceiptBatch(GoodsReceiptLine line, ReceivedBatch batch) {
        this.line = line;
        code = code(batch.code());
        expiryDate = batch.expiryDate();
        quantity = batch.quantity();
    }

    ReceivedBatch toReceived() { return new ReceivedBatch(code, expiryDate, quantity); }
}
