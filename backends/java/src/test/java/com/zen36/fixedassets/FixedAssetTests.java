package com.zen36.fixedassets;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.fixedassets.domain.*;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.function.Executable;

/** The money rules without a database, the cases of FixedAssetTests in .NET. */
class FixedAssetTests {

    private static final LocalDate JAN = LocalDate.of(2027, 1, 1);

    private static BigDecimal n(String v) { return new BigDecimal(v); }

    private static void refused(String code, Executable work) { assertEquals(code, assertThrows(DomainException.class, work).error().code()); }

    private static AssetCategory category(DepreciationMethod method, Integer life, String rate) {
        return AssetCategory.create("veh", "Vehicles", method, life, rate == null ? null : n(rate), "1500", "1590", "6500", "7900");
    }

    private static AssetTerms terms(String cost, String residual, String opening, LocalDate depreciatedTo) {
        return new AssetTerms(JAN, n(cost), n(residual), "1010", null, n(opening), depreciatedTo);
    }

    private static FixedAsset asset(AssetCategory category, AssetTerms terms, boolean posted) {
        var asset = FixedAsset.create("FA-000001", category, "Truck", null, null, null, terms, 2);
        if (posted) {
            asset.approve("checker", null);
            asset.markPosted(UUID.randomUUID());
        }
        return asset;
    }

    /** 1,000 less 100 over 7 months. */
    private static FixedAsset asset(boolean posted) { return asset(category(DepreciationMethod.StraightLine, 7, null), terms("1000", "100", "0", null), posted); }

    private static List<String> text(List<JournalLine> lines) {
        return lines.stream().map(l -> l.account() + " " + l.debit().stripTrailingZeros().toPlainString() + " " + l.credit().stripTrailingZeros().toPlainString()).toList();
    }

    @Test
    void straight_line_last_month_takes_the_rounding_rest() {
        var rows = asset(true).project(JAN.plusMonths(20), 2);
        assertEquals(7, rows.size()); // nothing after its life
        rows.subList(0, 6).forEach(r -> assertEquals(n("128.57"), r.charge()));
        assertEquals(n("128.58"), rows.getLast().charge());
        assertEquals(n("100.00"), rows.getLast().netBookValue());
    }

    @Test
    void reducing_balance_charges_on_net_book_value() {
        var asset = asset(category(DepreciationMethod.ReducingBalance, null, "12"), terms("1200", "0", "0", null), true);
        assertEquals(List.of(n("12.00"), n("11.88")), asset.project(JAN.plusMonths(1), 2).stream().map(ScheduleRow::charge).toList());
    }

    @Test
    void a_run_catches_up_missed_months_and_posts_per_account() {
        var run = DepreciationRun.create(JAN.plusMonths(2), List.of(asset(true), asset(false)), 2);
        assertEquals(1, run.getLines().size()); // the unposted asset is not in service
        assertEquals(n("385.71"), run.getTotal());
        assertEquals("DEP-2027-03", run.getNumber());
        assertEquals(LocalDate.of(2027, 3, 31), run.journalDate());
        assertEquals(List.of("6500 385.71 0", "1590 0 385.71"), text(run.journalLines()));
        refused("fa.nothing_to_depreciate", () -> DepreciationRun.create(JAN, List.of(asset(false)), 2));
        refused("fa.month_invalid", () -> DepreciationRun.create(LocalDate.of(2027, 1, 31), List.of(asset(true)), 2));
    }

    @Test
    void applying_depreciation_moves_the_asset_on() {
        var asset = asset(true);
        asset.applyDepreciation(JAN, n("128.57"));
        assertEquals(n("871.43"), asset.getNetBookValue());
        assertEquals(n("128.57"), asset.project(JAN.plusMonths(1), 2).getFirst().charge());
        refused("fa.depreciation_too_large", () -> asset.applyDepreciation(JAN.plusMonths(1), n("900")));
    }

    @Test
    void a_taken_on_asset_carries_opening_depreciation() {
        var asset = asset(category(DepreciationMethod.StraightLine, 7, null), terms("1000", "100", "300", JAN.plusMonths(1)), true);
        assertEquals(List.of("1500 1000 0", "1590 0 300", "1010 0 700"), text(asset.acquisitionLines()));
        var rows = asset.project(JAN.plusMonths(2), 2);
        assertEquals(1, rows.size());
        assertEquals(JAN.plusMonths(2), rows.getFirst().month());
        assertEquals(n("128.57"), rows.getFirst().charge());
        refused("fa.asset_dates_invalid", () -> asset(category(DepreciationMethod.StraightLine, 7, null), terms("1000", "0", "300", null), false));
    }

    @Test
    void disposal_books_gain_or_loss() {
        for (var c : List.of("500 7900_0_128.57", "0 7900_371.43_0")) { // sold above its value of 371.43; written off
            var proceeds = n(c.split(" ")[0]);
            var asset = asset(true);
            asset.applyDepreciation(JAN.plusMonths(4), n("628.57"));
            var disposal = AssetDisposal.create("DSP-1", asset, LocalDate.of(2027, 6, 10), proceeds, proceeds.signum() > 0 ? "1010" : null, "Sold", 2);
            var lines = text(disposal.journalLines(asset));
            assertTrue(lines.containsAll(List.of("1590 628.57 0", "1500 0 1000", c.split(" ")[1].replace('_', ' '))), lines.toString());
            disposal.applyTo(asset);
            assertTrue(asset.isDisposed());
            assertTrue(asset.project(JAN.plusMonths(12), 2).isEmpty());
        }
    }

    @Test
    void refusals() {
        refused("fa.depreciation_due", () -> AssetDisposal.create("DSP-1", asset(true), LocalDate.of(2027, 3, 5), n("0"), null, "Scrapped", 2));
        refused("fa.proceeds_account_required", () -> AssetDisposal.create("DSP-1", asset(true), JAN, n("10"), null, "Sold", 2));
        refused("fa.asset_not_in_service", () -> AssetDisposal.create("DSP-1", asset(false), JAN, n("0"), null, "x", 2));
        refused("fa.method_terms_invalid", () -> category(DepreciationMethod.StraightLine, null, "10"));
        refused("fa.method_terms_invalid", () -> category(DepreciationMethod.ReducingBalance, null, "150"));
        refused("fa.not_postable", () -> asset(false).markPosted(UUID.randomUUID()));
        refused("fa.asset_posted", () -> asset(true).correct(terms("1", "0", "0", null), 2));
        refused("fa.asset_amounts_invalid", () -> asset(category(DepreciationMethod.StraightLine, 7, null), terms("10.001", "0", "0", null), false));
    }
}
