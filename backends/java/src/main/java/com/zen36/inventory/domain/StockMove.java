package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** Stock card row: one item's movement in one warehouse. Written once, never changed. */
@Entity
@Table(name = "stock_moves", schema = "inv")
public class StockMove {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "document_id", nullable = false)
    private UUID documentId;

    @Column(name = "document_number", nullable = false, length = 20)
    private String documentNumber;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private StockDocumentKind kind;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "item_id", nullable = false)
    private UUID itemId;

    @Column(name = "warehouse_id", nullable = false)
    private UUID warehouseId;

    /** Signed, like value: positive in, negative out. */
    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    @Column(name = "value", nullable = false, precision = 19, scale = 4)
    private BigDecimal value;

    @Column(name = "quantity_after", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantityAfter;

    @Column(name = "value_after", nullable = false, precision = 19, scale = 4)
    private BigDecimal valueAfter;

    protected StockMove() { }

    StockMove(StockDocument document, BigDecimal quantity, BigDecimal value, StockBalance after) {
        documentId = document.getId();
        documentNumber = document.getNumber();
        kind = document.getKind();
        date = document.getDate();
        itemId = after.getItemId();
        warehouseId = after.getWarehouseId();
        this.quantity = quantity;
        this.value = value;
        quantityAfter = after.getQuantity();
        valueAfter = after.getValue();
    }

    public UUID getDocumentId() { return documentId; }

    public String getDocumentNumber() { return documentNumber; }

    public StockDocumentKind getKind() { return kind; }

    public LocalDate getDate() { return date; }

    public UUID getItemId() { return itemId; }

    public UUID getWarehouseId() { return warehouseId; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getValue() { return value; }

    public BigDecimal getQuantityAfter() { return quantityAfter; }

    public BigDecimal getValueAfter() { return valueAfter; }
}
