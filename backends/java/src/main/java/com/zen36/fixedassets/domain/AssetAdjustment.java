package com.zen36.fixedassets.domain;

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
 * Changes a posted asset's value (approval "fa.adjustment"). Depreciation must be charged up to the month before, so the new value is re-spread
 * from that month on. One open adjustment per asset; none while a run is open.
 */
@Entity
@Table(name = "adjustments", schema = "fa")
@SQLRestriction("is_deleted = false")
public class AssetAdjustment extends FaDocument {

    public static final String RECORD_TYPE = "fa.adjustment";

    @Column(name = "asset_id", nullable = false)
    private UUID assetId;

    @Column(name = "asset_number", nullable = false, length = 20)
    private String assetNumber;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private AdjustmentKind kind;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Column(name = "contra_account_code", nullable = false, length = 20)
    private String contraAccountCode;

    @Column(name = "reason", nullable = false, length = 200)
    private String reason;

    protected AssetAdjustment() { }

    public static AssetAdjustment create(String number, FixedAsset asset, AdjustmentKind kind, LocalDate date, BigDecimal amount, String contraAccount, String reason, int decimals) {
        if (!asset.isInService()) {
            throw FaErrors.assetNotInService(asset.getNumber()).toException();
        }
        if (unfit(contraAccount, 20) || unfit(reason, 200)) {
            throw FaErrors.ADJUSTMENT_FIELDS_REQUIRED.toException();
        }
        if (amount.signum() <= 0 || !fits(amount, decimals)
            || kind == AdjustmentKind.Impairment && amount.compareTo(asset.getNetBookValue().subtract(asset.getResidualValue())) > 0) {
            throw FaErrors.adjustmentAmountInvalid(asset.getNumber()).toException();
        }
        var month = firstOfMonth(date);
        if (date.isBefore(asset.getAcquisitionDate()) || asset.getDepreciatedToMonth() != null && !asset.getDepreciatedToMonth().isBefore(month)) {
            throw FaErrors.adjustmentDateInvalid(asset.getNumber()).toException();
        }
        var dueThrough = month.minusMonths(1);
        if (!asset.project(dueThrough, decimals).isEmpty()) {
            throw FaErrors.depreciationDue(asset.getNumber(), dueThrough).toException();
        }
        var adjustment = new AssetAdjustment();
        adjustment.setNumber(number);
        adjustment.assetId = asset.getId();
        adjustment.assetNumber = asset.getNumber();
        adjustment.kind = kind;
        adjustment.date = date;
        adjustment.amount = amount;
        adjustment.contraAccountCode = contraAccount.trim();
        adjustment.reason = reason.trim();
        return adjustment;
    }

    public List<JournalLine> journalLines(FixedAsset asset) {
        return kind == AdjustmentKind.Impairment ? List.of(JournalLine.debit(contraAccountCode, amount), JournalLine.credit(asset.getAccumulatedDepreciationAccountCode(), amount))
            : List.of(JournalLine.debit(asset.getAssetAccountCode(), amount), JournalLine.credit(contraAccountCode, amount));
    }

    /** Changes the asset once the journal is in the ledger. */
    public void applyTo(FixedAsset asset) { asset.applyAdjustment(kind, amount, firstOfMonth(date)); }

    public UUID getAssetId() { return assetId; }

    public String getAssetNumber() { return assetNumber; }

    public AdjustmentKind getKind() { return kind; }

    public LocalDate getDate() { return date; }

    public BigDecimal getAmount() { return amount; }

    public String getContraAccountCode() { return contraAccountCode; }

    public String getReason() { return reason; }
}
