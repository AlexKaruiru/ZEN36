package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** On hand and value of one item in one warehouse. Average cost = value / quantity. Never negative. Read it only under the stock lock. */
@Entity
@Table(name = "stock_balances", schema = "inv")
public class StockBalance {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "item_id", nullable = false)
    private UUID itemId;

    @Column(name = "warehouse_id", nullable = false)
    private UUID warehouseId;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity = BigDecimal.ZERO;

    @Column(name = "value", nullable = false, precision = 19, scale = 4)
    private BigDecimal value = BigDecimal.ZERO;

    /** Stock posts in date order, so averages stay right. */
    @Column(name = "last_move_date")
    private LocalDate lastMoveDate;

    protected StockBalance() { }

    public StockBalance(UUID itemId, UUID warehouseId) {
        this.itemId = itemId;
        this.warehouseId = warehouseId;
    }

    /** Both signed. */
    void apply(LocalDate date, BigDecimal quantityChange, BigDecimal valueChange) {
        quantity = quantity.add(quantityChange);
        value = quantity.signum() == 0 ? BigDecimal.ZERO : value.add(valueChange);
        lastMoveDate = lastMoveDate != null && lastMoveDate.isAfter(date) ? lastMoveDate : date;
    }

    public UUID getItemId() { return itemId; }

    public UUID getWarehouseId() { return warehouseId; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getValue() { return value; }

    public LocalDate getLastMoveDate() { return lastMoveDate; }
}
