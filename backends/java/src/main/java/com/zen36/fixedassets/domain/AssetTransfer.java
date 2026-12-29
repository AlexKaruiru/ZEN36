package com.zen36.fixedassets.domain;


import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.UUID;

/** Location history: one row per move. Written once; no journal (the value does not change). */
@Entity
@Table(name = "transfers", schema = "fa")
public class AssetTransfer extends AuditableEntity {

    @Column(name = "asset_id", nullable = false)
    private UUID assetId;

    @Column(name = "from_location", length = 100)
    private String fromLocation;

    @Column(name = "to_location", length = 100)
    private String toLocation;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "reason", length = 200)
    private String reason;

    protected AssetTransfer() { }

    /** After the move: the asset is already at its new location. */
    public AssetTransfer(FixedAsset asset, String fromLocation, LocalDate date, String reason) {
        assetId = asset.getId();
        this.fromLocation = fromLocation;
        toLocation = asset.getLocation();
        this.date = date;
        this.reason = Checks.clean(reason);
    }

    public UUID getAssetId() { return assetId; }

    public String getFromLocation() { return fromLocation; }

    public String getToLocation() { return toLocation; }

    public LocalDate getDate() { return date; }

    public String getReason() { return reason; }
}
