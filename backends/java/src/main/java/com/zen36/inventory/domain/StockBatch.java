package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** What the supplier made in one go: one number on the box, one expiry date. Neither ever changes. */
@Entity
@Table(name = "stock_batches", schema = "inv")
public class StockBatch {

    public static final int CODE_MAX_LENGTH = 50;
    /** For stock that comes back from before the item was kept in batches. */
    public static final String UNKNOWN = "UNKNOWN";

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "item_id", nullable = false)
    private UUID itemId;

    @Column(name = "code", nullable = false, length = CODE_MAX_LENGTH)
    private String code;

    @Column(name = "expiry_date")
    private LocalDate expiryDate;

    protected StockBatch() { }

    StockBatch(UUID itemId, String code, LocalDate expiryDate) {
        this.itemId = itemId;
        this.code = code;
        this.expiryDate = expiryDate;
    }

    boolean expiredOn(LocalDate date) { return expiryDate != null && expiryDate.isBefore(date); }

    BatchQuantity of(BigDecimal quantity) { return new BatchQuantity(code, expiryDate, quantity); }

    public UUID getId() { return id; }

    public UUID getItemId() { return itemId; }

    public String getCode() { return code; }

    public LocalDate getExpiryDate() { return expiryDate; }
}
