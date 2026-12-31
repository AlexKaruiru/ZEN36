package com.zen36.inventory.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** An item or a whole group that an offer is for. */
@Entity
@Table(name = "offer_scopes", schema = "inv")
public class OfferScope {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "offer_id", nullable = false)
    private Offer parent;

    @Column(name = "item_code", length = 30)
    private String itemCode;

    @Column(name = "group_code", length = 30)
    private String groupCode;

    protected OfferScope() { }

    OfferScope(Offer parent, String itemCode, String groupCode) {
        this.parent = parent;
        this.itemCode = itemCode;
        this.groupCode = groupCode;
    }

    public UUID getId() { return id; }

    public String getItemCode() { return itemCode; }

    public String getGroupCode() { return groupCode; }
}
