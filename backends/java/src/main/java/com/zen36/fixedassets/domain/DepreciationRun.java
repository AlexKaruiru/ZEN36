package com.zen36.fixedassets.domain;


import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.TreeMap;
import java.util.function.Function;
import org.hibernate.annotations.SQLRestriction;

/**
 * One month's depreciation for every asset in service (approval "fa.depreciation_run"). Runs go month by month. An asset that missed months
 * (e.g. registered late) is caught up in the run, charged in that month's journal. Journal (dated the month end): Dr depreciation expense,
 * Cr accumulated depreciation, grouped per account.
 */
@Entity
@Table(name = "depreciation_runs", schema = "fa")
@SQLRestriction("is_deleted = false")
public class DepreciationRun extends FaDocument {

    public static final String RECORD_TYPE = "fa.depreciation_run";

    @Column(name = "month", nullable = false)
    private LocalDate month;

    @Column(name = "total", nullable = false, precision = 19, scale = 4)
    private BigDecimal total;

    @OneToMany(mappedBy = "run", cascade = CascadeType.PERSIST)
    @OrderBy("assetNumber")
    private List<DepreciationRunLine> lines = new ArrayList<>();

    protected DepreciationRun() { }

    public static DepreciationRun create(LocalDate month, Collection<FixedAsset> assets, int decimals) {
        if (month.getDayOfMonth() != 1) {
            throw FaErrors.MONTH_INVALID.toException();
        }
        var run = new DepreciationRun();
        run.month = month;
        run.setNumber("DEP-" + month.toString().substring(0, 7));
        assets.stream().filter(FixedAsset::isInService).sorted(Comparator.comparing(FixedAsset::getNumber)).forEach(asset -> {
            var charge = asset.project(month, decimals).stream().map(ScheduleRow::charge).reduce(BigDecimal.ZERO, BigDecimal::add);
            if (charge.signum() > 0) {
                run.lines.add(new DepreciationRunLine(run, asset, charge));
            }
        });
        if (run.lines.isEmpty()) {
            throw FaErrors.nothingToDepreciate(month).toException();
        }
        run.total = run.lines.stream().map(DepreciationRunLine::getAmount).reduce(BigDecimal.ZERO, BigDecimal::add);
        return run;
    }

    public List<JournalLine> journalLines() {
        var journal = new ArrayList<JournalLine>();
        totals(DepreciationRunLine::getExpenseAccountCode).forEach((account, amount) -> journal.add(JournalLine.debit(account, amount)));
        totals(DepreciationRunLine::getAccumulatedAccountCode).forEach((account, amount) -> journal.add(JournalLine.credit(account, amount)));
        return journal;
    }

    private TreeMap<String, BigDecimal> totals(Function<DepreciationRunLine, String> account) {
        var totals = new TreeMap<String, BigDecimal>();
        lines.forEach(l -> totals.merge(account.apply(l), l.getAmount(), BigDecimal::add));
        return totals;
    }

    /** The month end. */
    public LocalDate journalDate() { return month.plusMonths(1).minusDays(1); }

    public List<DepreciationRunLine> getLines() { return List.copyOf(lines); }

    public LocalDate getMonth() { return month; }

    public BigDecimal getTotal() { return total; }
}
