package com.zen36.fixedassets.domain;


import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.firstOfMonth;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Objects;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * An asset in the register. Life: created (approval "fa.asset"), posted (Dr asset cost, Cr funding account; an existing asset taken on with
 * opening depreciation also credits accumulated depreciation), in service and depreciated by monthly runs, disposed. Depreciation is charged for
 * the full month from depreciationStartMonth (default: the acquisition month); none in months after disposal.
 */
@Entity
@Table(name = "assets", schema = "fa")
@SQLRestriction("is_deleted = false")
public class FixedAsset extends FaDocument {

    public static final String RECORD_TYPE = "fa.asset";
    private static final BigDecimal YEAR_PERCENT = BigDecimal.valueOf(1200);

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "description", length = 500)
    private String description;

    @Column(name = "location", length = 100)
    private String location;

    @Column(name = "serial_number", length = 100)
    private String serialNumber;

    @Column(name = "category_id", nullable = false)
    private UUID categoryId;

    @Column(name = "category_code", nullable = false, length = 20)
    private String categoryCode;

    @Column(name = "acquisition_date", nullable = false)
    private LocalDate acquisitionDate;

    @Column(name = "cost", nullable = false, precision = 19, scale = 4)
    private BigDecimal cost;

    @Column(name = "residual_value", nullable = false, precision = 19, scale = 4)
    private BigDecimal residualValue;

    @Column(name = "funding_account_code", nullable = false, length = 20)
    private String fundingAccountCode;

    @Enumerated(EnumType.STRING)
    @Column(name = "method", nullable = false, length = 20)
    private DepreciationMethod method;

    @Column(name = "useful_life_months")
    private Integer usefulLifeMonths;

    @Column(name = "annual_rate_percent", precision = 7, scale = 4)
    private BigDecimal annualRatePercent;

    @Column(name = "asset_account_code", nullable = false, length = 20)
    private String assetAccountCode;

    @Column(name = "accumulated_depreciation_account_code", nullable = false, length = 20)
    private String accumulatedDepreciationAccountCode;

    @Column(name = "depreciation_expense_account_code", nullable = false, length = 20)
    private String depreciationExpenseAccountCode;

    @Column(name = "disposal_account_code", nullable = false, length = 20)
    private String disposalAccountCode;

    @Column(name = "depreciation_start_month", nullable = false)
    private LocalDate depreciationStartMonth;

    @Column(name = "opening_accumulated_depreciation", nullable = false, precision = 19, scale = 4)
    private BigDecimal openingAccumulatedDepreciation;

    @Column(name = "accumulated_depreciation", nullable = false, precision = 19, scale = 4)
    private BigDecimal accumulatedDepreciation;

    /** Last month depreciation was charged for; null = none yet. */
    @Column(name = "depreciated_to_month")
    private LocalDate depreciatedToMonth;

    @Column(name = "disposed_on")
    private LocalDate disposedOn;

    /**
     * Set by a posted addition, revaluation or impairment: from this month straight line spreads what is left to depreciate
     * (cost - residual - rebaseAccumulated) over the months of life still left.
     */
    @Column(name = "rebase_month")
    private LocalDate rebaseMonth;

    @Column(name = "rebase_accumulated", nullable = false, precision = 19, scale = 4)
    private BigDecimal rebaseAccumulated = BigDecimal.ZERO;

    protected FixedAsset() { }

    public static FixedAsset create(String number, AssetCategory category, String name, String description, String location, String serialNumber, AssetTerms terms, int decimals) {
        if (!category.isActive()) {
            throw FaErrors.categoryInactive(category.getCode()).toException();
        }
        var asset = new FixedAsset();
        asset.setNumber(number);
        asset.categoryId = category.getId();
        asset.categoryCode = category.getCode();
        asset.method = category.getMethod();
        asset.usefulLifeMonths = category.getUsefulLifeMonths();
        asset.annualRatePercent = category.getAnnualRatePercent();
        asset.assetAccountCode = category.getAssetAccountCode();
        asset.accumulatedDepreciationAccountCode = category.getAccumulatedDepreciationAccountCode();
        asset.depreciationExpenseAccountCode = category.getDepreciationExpenseAccountCode();
        asset.disposalAccountCode = category.getDisposalAccountCode();
        asset.updateDetails(name, description, location, serialNumber);
        asset.setTerms(terms, decimals);
        return asset;
    }

    /** Name, description, location and serial number: no approval needed, any time before disposal. */
    public void updateDetails(String name, String description, String location, String serialNumber) {
        if (unfit(name, 200) || longer(description, 500) || longer(location, 100) || longer(serialNumber, 100)) {
            throw FaErrors.NAME_REQUIRED.toException();
        }
        this.name = name.trim();
        this.description = clean(description);
        this.location = clean(location);
        this.serialNumber = clean(serialNumber);
    }

    /** Changes cost and dates before the asset is posted; it needs approval again. */
    public void correct(AssetTerms terms, int decimals) {
        if (isPosted()) {
            throw FaErrors.assetAlreadyPosted(getNumber()).toException();
        }
        setTerms(terms, decimals);
        markEdited();
    }

    /** Dr asset cost; Cr accumulated depreciation (opening, if any); Cr funding account for the rest. */
    public List<JournalLine> acquisitionLines() {
        var lines = new ArrayList<JournalLine>();
        lines.add(JournalLine.debit(assetAccountCode, cost));
        if (openingAccumulatedDepreciation.signum() > 0) {
            lines.add(JournalLine.credit(accumulatedDepreciationAccountCode, openingAccumulatedDepreciation));
        }
        var funded = cost.subtract(openingAccumulatedDepreciation);
        if (funded.signum() > 0) {
            lines.add(JournalLine.credit(fundingAccountCode, funded));
        }
        return lines;
    }

    /** The first month that is not charged yet. */
    public LocalDate nextMonth() { return depreciatedToMonth == null ? depreciationStartMonth : depreciatedToMonth.plusMonths(1); }

    /** Depreciation not yet charged, month by month, up to and including through. */
    public List<ScheduleRow> project(LocalDate through, int decimals) {
        var rows = new ArrayList<ScheduleRow>();
        if (isDisposed()) {
            return rows;
        }
        var month = nextMonth().isBefore(depreciationStartMonth) ? depreciationStartMonth : nextMonth();
        var depreciable = cost.subtract(residualValue);
        var accumulated = accumulatedDepreciation;
        while (!month.isAfter(through) && accumulated.compareTo(depreciable) < 0) {
            var remaining = depreciable.subtract(accumulated);
            BigDecimal charge;
            if (method == DepreciationMethod.StraightLine) {
                var last = monthsBetween(depreciationStartMonth, month) >= usefulLifeMonths - 1;
                charge = last ? remaining : monthly(depreciable, decimals).min(remaining);
            } else {
                charge = cost.subtract(accumulated).multiply(annualRatePercent).divide(YEAR_PERCENT, decimals, RoundingMode.HALF_UP).min(remaining);
            }
            if (charge.signum() <= 0) {
                break; // reducing balance has rounded down to nothing
            }
            accumulated = accumulated.add(charge);
            rows.add(new ScheduleRow(month, charge, accumulated, cost.subtract(accumulated)));
            month = month.plusMonths(1);
        }
        return rows;
    }

    /** What straight line charges in a normal month. */
    private BigDecimal monthly(BigDecimal depreciable, int decimals) {
        return rebaseMonth == null ? depreciable.divide(BigDecimal.valueOf(usefulLifeMonths), decimals, RoundingMode.HALF_UP)
            : depreciable.subtract(rebaseAccumulated).divide(BigDecimal.valueOf(Math.max(1, usefulLifeMonths - monthsBetween(depreciationStartMonth, rebaseMonth))), decimals, RoundingMode.HALF_UP);
    }

    public void applyDepreciation(LocalDate month, BigDecimal amount) {
        checkInService();
        if (amount.signum() < 0 || accumulatedDepreciation.add(amount).compareTo(cost.subtract(residualValue)) > 0) {
            throw FaErrors.depreciationTooLarge(getNumber()).toException();
        }
        accumulatedDepreciation = accumulatedDepreciation.add(amount);
        depreciatedToMonth = month;
    }

    /** Dr accumulated depreciation, Dr proceeds account, Cr asset cost; the gain (Cr) or loss (Dr) on the disposal account. Gain = proceeds - net book value. */
    public List<JournalLine> disposalLines(BigDecimal proceeds, String proceedsAccount) {
        var lines = new ArrayList<JournalLine>();
        if (accumulatedDepreciation.signum() > 0) {
            lines.add(JournalLine.debit(accumulatedDepreciationAccountCode, accumulatedDepreciation));
        }
        if (proceeds.signum() > 0) {
            lines.add(JournalLine.debit(proceedsAccount, proceeds));
        }
        lines.add(JournalLine.credit(assetAccountCode, cost));
        var gain = proceeds.subtract(getNetBookValue());
        if (gain.signum() > 0) {
            lines.add(JournalLine.credit(disposalAccountCode, gain));
        } else if (gain.signum() < 0) {
            lines.add(JournalLine.debit(disposalAccountCode, gain.negate()));
        }
        return lines;
    }

    /**
     * Addition and revaluation raise the cost; impairment adds to accumulated depreciation (and impairment), never below the residual value.
     * Depreciation from month on is re-spread (see rebaseMonth).
     */
    public void applyAdjustment(AdjustmentKind kind, BigDecimal amount, LocalDate month) {
        checkInService();
        if (amount.signum() <= 0 || kind == AdjustmentKind.Impairment && amount.compareTo(getNetBookValue().subtract(residualValue)) > 0) {
            throw FaErrors.adjustmentAmountInvalid(getNumber()).toException();
        }
        if (kind == AdjustmentKind.Impairment) {
            accumulatedDepreciation = accumulatedDepreciation.add(amount);
        } else {
            cost = cost.add(amount);
        }
        rebaseMonth = month.isBefore(depreciationStartMonth) ? depreciationStartMonth : month;
        rebaseAccumulated = accumulatedDepreciation;
    }

    /** Moves the asset; returns where it was. The service writes the transfer history row. */
    public String moveTo(String place) {
        if (isDisposed()) {
            throw FaErrors.assetNotInService(getNumber()).toException();
        }
        var to = clean(place);
        if (longer(to, 100) || Objects.equals(to, location)) {
            throw FaErrors.transferInvalid(getNumber()).toException();
        }
        var from = location;
        location = to;
        return from;
    }

    public void markDisposed(LocalDate date) {
        checkInService();
        disposedOn = date;
    }

    private void checkInService() {
        if (!isInService()) {
            throw FaErrors.assetNotInService(getNumber()).toException();
        }
    }

    static int monthsBetween(LocalDate from, LocalDate to) { return (to.getYear() - from.getYear()) * 12 + to.getMonthValue() - from.getMonthValue(); }

    private void setTerms(AssetTerms t, int decimals) {
        var opening = t.openingAccumulatedDepreciation();
        if (t.cost().signum() <= 0 || t.residualValue().signum() < 0 || t.residualValue().compareTo(t.cost()) >= 0 || opening.signum() < 0
            || opening.compareTo(t.cost().subtract(t.residualValue())) > 0 || !fits(t.cost(), decimals) || !fits(t.residualValue(), decimals) || !fits(opening, decimals)) {
            throw FaErrors.ASSET_AMOUNTS_INVALID.toException();
        }
        var start = t.depreciationStartMonth() == null ? firstOfMonth(t.acquisitionDate()) : t.depreciationStartMonth();
        var to = t.depreciatedToMonth();
        if (start.getDayOfMonth() != 1 || start.isBefore(firstOfMonth(t.acquisitionDate())) || (opening.signum() > 0) != (to != null)
            || to != null && (to.getDayOfMonth() != 1 || to.isBefore(start))) {
            throw FaErrors.ASSET_DATES_INVALID.toException();
        }
        if (unfit(t.fundingAccountCode(), 20)) {
            throw FaErrors.FUNDING_ACCOUNT_REQUIRED.toException();
        }
        acquisitionDate = t.acquisitionDate();
        cost = t.cost();
        residualValue = t.residualValue();
        fundingAccountCode = t.fundingAccountCode().trim();
        depreciationStartMonth = start;
        openingAccumulatedDepreciation = opening;
        accumulatedDepreciation = opening;
        depreciatedToMonth = to;
    }

    public BigDecimal getNetBookValue() { return cost.subtract(accumulatedDepreciation); }

    public boolean isDisposed() { return disposedOn != null; }

    public boolean isInService() { return isPosted() && !isDisposed(); }

    public String getName() { return name; }

    public String getDescription() { return description; }

    public String getLocation() { return location; }

    public String getSerialNumber() { return serialNumber; }

    public UUID getCategoryId() { return categoryId; }

    public String getCategoryCode() { return categoryCode; }

    public LocalDate getAcquisitionDate() { return acquisitionDate; }

    public BigDecimal getCost() { return cost; }

    public BigDecimal getResidualValue() { return residualValue; }

    public String getFundingAccountCode() { return fundingAccountCode; }

    public DepreciationMethod getMethod() { return method; }

    public Integer getUsefulLifeMonths() { return usefulLifeMonths; }

    public BigDecimal getAnnualRatePercent() { return annualRatePercent; }

    public String getAssetAccountCode() { return assetAccountCode; }

    public String getAccumulatedDepreciationAccountCode() { return accumulatedDepreciationAccountCode; }

    public String getDepreciationExpenseAccountCode() { return depreciationExpenseAccountCode; }

    public String getDisposalAccountCode() { return disposalAccountCode; }

    public LocalDate getDepreciationStartMonth() { return depreciationStartMonth; }

    public BigDecimal getOpeningAccumulatedDepreciation() { return openingAccumulatedDepreciation; }

    public BigDecimal getAccumulatedDepreciation() { return accumulatedDepreciation; }

    public LocalDate getDepreciatedToMonth() { return depreciatedToMonth; }

    public LocalDate getDisposedOn() { return disposedOn; }

    public LocalDate getRebaseMonth() { return rebaseMonth; }

    public BigDecimal getRebaseAccumulated() { return rebaseAccumulated; }
}
