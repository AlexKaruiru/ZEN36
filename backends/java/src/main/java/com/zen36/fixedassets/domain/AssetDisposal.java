package com.zen36.fixedassets.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.firstOfMonth;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * Sale or write-off of an asset (approval "fa.disposal"). Depreciation must be up to date to the month before the disposal month; none is charged
 * after it. The gain or loss (proceeds - net book value) is worked out when it posts.
 */
@Entity
@Table(name = "disposals", schema = "fa")
@SQLRestriction("is_deleted = false")
public class AssetDisposal extends FaDocument {

    public static final String RECORD_TYPE = "fa.disposal";

    @Column(name = "asset_id", nullable = false)
    private UUID assetId;

    @Column(name = "asset_number", nullable = false, length = 20)
    private String assetNumber;

    @Column(name = "disposal_date", nullable = false)
    private LocalDate disposalDate;

    @Column(name = "proceeds", nullable = false, precision = 19, scale = 4)
    private BigDecimal proceeds;

    @Column(name = "proceeds_account_code", length = 20)
    private String proceedsAccountCode;

    @Column(name = "reason", nullable = false, length = 200)
    private String reason;

    @Column(name = "gain_or_loss", precision = 19, scale = 4)
    private BigDecimal gainOrLoss;

    protected AssetDisposal() { }

    public static AssetDisposal create(String number, FixedAsset asset, LocalDate date, BigDecimal proceeds, String proceedsAccount, String reason, int decimals) {
        if (!asset.isInService()) {
            throw FaErrors.assetNotInService(asset.getNumber()).toException();
        }
        if (unfit(reason, 200)) {
            throw FaErrors.NAME_REQUIRED.toException();
        }
        if (proceeds.signum() < 0 || !fits(proceeds, decimals)) {
            throw FaErrors.PROCEEDS_INVALID.toException();
        }
        var account = clean(proceedsAccount);
        if (proceeds.signum() > 0 && account == null) {
            throw FaErrors.PROCEEDS_ACCOUNT_REQUIRED.toException();
        }
        var month = firstOfMonth(date);
        if (date.isBefore(asset.getAcquisitionDate()) || asset.getDepreciatedToMonth() != null && asset.getDepreciatedToMonth().isAfter(month)) {
            throw FaErrors.disposalDateInvalid(asset.getNumber()).toException();
        }
        var dueThrough = month.minusMonths(1);
        if (!asset.project(dueThrough, decimals).isEmpty()) {
            throw FaErrors.depreciationDue(asset.getNumber(), dueThrough).toException();
        }
        var disposal = new AssetDisposal();
        disposal.setNumber(number);
        disposal.assetId = asset.getId();
        disposal.assetNumber = asset.getNumber();
        disposal.disposalDate = date;
        disposal.proceeds = proceeds;
        disposal.proceedsAccountCode = proceeds.signum() > 0 ? account : null;
        disposal.reason = reason.trim();
        return disposal;
    }

    public List<JournalLine> journalLines(FixedAsset asset) { return asset.disposalLines(proceeds, proceedsAccountCode); }

    /** Takes the asset out of service once the journal is in the ledger. */
    public void applyTo(FixedAsset asset) {
        gainOrLoss = proceeds.subtract(asset.getNetBookValue());
        asset.markDisposed(disposalDate);
    }

    public UUID getAssetId() { return assetId; }

    public String getAssetNumber() { return assetNumber; }

    public LocalDate getDisposalDate() { return disposalDate; }

    public BigDecimal getProceeds() { return proceeds; }

    public String getProceedsAccountCode() { return proceedsAccountCode; }

    public String getReason() { return reason; }

    public BigDecimal getGainOrLoss() { return gainOrLoss; }
}
