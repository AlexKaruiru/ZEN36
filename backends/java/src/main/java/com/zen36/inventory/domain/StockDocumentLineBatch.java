package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** One batch of a stock document line. */
@Entity
@Table(name = "stock_document_line_batches", schema = "inv")
public class StockDocumentLineBatch {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "line_id", nullable = false)
    private StockDocumentLine line;

    @Column(name = "code", nullable = false, length = StockBatch.CODE_MAX_LENGTH)
    private String code;

    @Column(name = "expiry_date")
    private LocalDate expiryDate;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    protected StockDocumentLineBatch() { }

    StockDocumentLineBatch(StockDocumentLine line, BatchQuantity batch) {
        this.line = line;
        code = batch.code();
        expiryDate = batch.expiryDate();
        quantity = batch.quantity();
    }

    BatchQuantity toQuantity() { return new BatchQuantity(code, expiryDate, quantity); }
}
