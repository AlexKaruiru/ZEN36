package com.zen36.inventory.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** A barcode names one item, and either one unit of it or one of its packs. */
@Entity
@Table(name = "item_barcodes", schema = "inv")
public class ItemBarcode {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "item_id", nullable = false)
    private Item item;

    @Column(name = "code", nullable = false, length = 50)
    private String code;

    /** Name of the pack; null for one unit. */
    @Column(name = "pack", length = 20)
    private String pack;

    protected ItemBarcode() { }

    ItemBarcode(Item item, String code) {
        this.item = item;
        this.code = code;
    }

    void setPack(String pack) { this.pack = pack; }

    public String getCode() { return code; }

    public String getPack() { return pack; }
}
