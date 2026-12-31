package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/** One item of a stock document. */
@Entity
@Table(name = "stock_document_lines", schema = "inv")
public class StockDocumentLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "document_id", nullable = false)
    private StockDocument document;

    @Column(name = "item_id", nullable = false)
    private UUID itemId;

    @Column(name = "item_code", nullable = false, length = 30)
    private String itemCode;

    /** Moved quantity; for a count, the counted quantity. */
    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    /** For an issue only when goods go back to a supplier: what the supplier charged. They leave at average cost. */
    @Column(name = "unit_cost", precision = 19, scale = 6)
    private BigDecimal unitCost;

    /** CostChange: the costs made for all of the quantity. */
    @Column(name = "added_cost", precision = 19, scale = 4)
    private BigDecimal addedCost;

    /** Signed change in the (source) warehouse; set when posted. For a count: counted minus on hand. */
    @Column(name = "quantity_change", precision = 19, scale = 4)
    private BigDecimal quantityChange;

    /** Arrival: left with the transfer and will not come any more. */
    @Column(name = "missing", nullable = false, precision = 19, scale = 4)
    private BigDecimal missing = BigDecimal.ZERO;

    /** Value moved, unsigned; set when posted. For an arrival with that of what is missing. */
    @Column(name = "value", precision = 19, scale = 4)
    private BigDecimal value;

    /** As entered; filled in when posted if what expires first was taken. */
    @OneToMany(mappedBy = "line", cascade = CascadeType.ALL, orphanRemoval = true)
    private List<StockDocumentLineBatch> batches = new ArrayList<>();

    protected StockDocumentLine() { }

    StockDocumentLine(StockDocument document, Item item, BigDecimal quantity, BigDecimal unitCost, List<BatchQuantity> batches, BigDecimal addedCost) {
        this.document = document;
        itemId = item.getId();
        itemCode = item.getCode();
        this.quantity = quantity;
        this.unitCost = unitCost;
        this.addedCost = addedCost;
        batches.forEach(this::addBatch);
    }

    StockDocumentLine(StockDocument document, OnTheWay from, OnTheWay.Line line) {
        this.document = document;
        itemId = from.itemId();
        itemCode = from.itemCode();
        quantity = line.quantity();
        missing = line.missing();
        from.batchesOf(line).forEach(b -> batches.add(new StockDocumentLineBatch(this, b)));
    }

    /** Moved from a checked copy to the document that is corrected. */
    StockDocumentLine of(StockDocument other) {
        document = other;
        return this;
    }

    void addBatch(BatchQuantity batch) { batches.add(new StockDocumentLineBatch(this, batch)); }

    /** What expires first at the top. */
    public List<BatchQuantity> batches() { return batches.stream().map(StockDocumentLineBatch::toQuantity).sorted(BatchQuantity.FIRST_EXPIRED).toList(); }

    /** Of an arrival. */
    List<OnTheWay.Batch> arrived() { return batches.stream().map(StockDocumentLineBatch::toArrived).toList(); }

    void setPosted(BigDecimal change, BigDecimal moved) {
        quantityChange = change;
        value = moved;
    }

    public UUID getId() { return id; }

    public UUID getItemId() { return itemId; }

    public String getItemCode() { return itemCode; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getUnitCost() { return unitCost; }

    public BigDecimal getAddedCost() { return addedCost; }

    public BigDecimal getMissing() { return missing; }

    public BigDecimal getQuantityChange() { return quantityChange; }

    public BigDecimal getValue() { return value; }
}
