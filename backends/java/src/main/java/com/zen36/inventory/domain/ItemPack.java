package com.zen36.inventory.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.List;
import java.util.UUID;

/** Several units sold as one, such as a carton of 24. */
@Entity
@Table(name = "item_packs", schema = "inv")
public class ItemPack {

    /** What the caller wants; barcodes: of the whole pack. */
    public record Spec(String name, BigDecimal quantity, BigDecimal price, List<String> barcodes) { }

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "item_id", nullable = false)
    private Item item;

    @Column(name = "name", nullable = false, length = 20)
    private String name;

    @Column(name = "quantity", nullable = false, precision = 19, scale = 4)
    private BigDecimal quantity;

    /** Of the whole pack, tax included; null: the unit price times the quantity. */
    @Column(name = "price", precision = 19, scale = 4)
    private BigDecimal price;

    protected ItemPack() { }

    ItemPack(Item item, String name) {
        this.item = item;
        this.name = name;
    }

    void set(BigDecimal quantity, BigDecimal price) {
        this.quantity = quantity;
        this.price = price;
    }

    public BigDecimal priceWith(BigDecimal unitPrice) {
        return price != null || unitPrice == null ? price : unitPrice.multiply(quantity).setScale(2, RoundingMode.HALF_UP);
    }

    public String getName() { return name; }

    public BigDecimal getQuantity() { return quantity; }

    public BigDecimal getPrice() { return price; }
}
