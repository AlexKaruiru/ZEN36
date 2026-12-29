package com.zen36.fixedassets;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.util.List;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET stories for assets on the Java backend, same amounts: one through to its disposal, and what the ledger or something open refuses. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,fa")
class FixedAssetsApiTests extends ApiTest {

    private static final String ASSET = "{'categoryCode':'%s','name':'%s','location':'Nairobi','serialNumber':'KDA 123A','terms':{'acquisitionDate':'%s','cost':%s,'residualValue':%s,"
        + "'fundingAccountCode':'2100'%s}}";

    private Reply ok(String who, String method, String path, String json) throws Exception { return expect(200, who, method, path, json); }

    private Reply get(String path) throws Exception { return ok("maker", "GET", path, null); }

    private Reply created(String path, String json) throws Exception { return expect(201, "maker", "POST", path, json); }

    private Reply approved(String path) throws Exception { return ok("checker", "POST", path + "/approve", "{'remarks':'ok'}"); }

    private Reply posted(String path, String json) throws Exception { return approved(path + "/" + created(path, json).text("id")); }

    private Reply run(String month) throws Exception { return posted("fa/depreciation-runs", "{'month':'" + month + "'}"); }

    private static String disposal(String asset, String date, String proceeds) {
        return "{'assetId':'%s','disposalDate':'%s','proceeds':%s,'proceedsAccountCode':'1010','reason':'Sold'}".formatted(asset, date, proceeds);
    }

    private static String change(String asset, String kind, String date, String amount, String account) {
        return "{'assetId':'%s','kind':'%s','date':'%s','amount':%s,'contraAccountCode':'%s','reason':'Valuer'}".formatted(asset, kind, date, amount, account);
    }

    @Test
    void assets_from_purchase_to_disposal() throws Exception {
        accounts("1010 Asset", "1500 Asset", "1590 Asset", "2100 Liability", "3200 Equity", "6500 Expense", "6590 Expense", "6900 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        categories();
        van();
        refusedByTheLedger();
        oneThingAtATime();
        settingsAndNotices();
    }

    private void categories() throws Exception {
        var json = "{'code':'%s','name':'%s','method':'StraightLine','usefulLifeMonths':%d,'assetAccountCode':'%s','accumulatedDepreciationAccountCode':'1590',"
            + "'depreciationExpenseAccountCode':'6500','disposalAccountCode':'6590'}";
        assertTrue(created("fa/categories", json.formatted("veh", "Motor vehicles", 60, "1500")).body().path("isActive").asBoolean());
        refused(409, "fa.category_code_taken", "maker", "POST", "fa/categories", json.formatted("VEH", "Again", 60, "1500"));
        refused(422, "fa.account_wrong_type", "maker", "POST", "fa/categories", json.formatted("BAD", "Wrong account", 60, "6500"));
        refused(404, "fa.account_not_found", "maker", "POST", "fa/categories", json.formatted("BAD", "No account", 60, "9999"));
        refused(400, "request.invalid", "maker", "POST", "fa/categories", "{'code':'','name':'x'}");
        created("fa/categories", json.formatted("SHORT", "Seven months", 7, "1500"));
        ok("maker", "POST", "fa/categories/SHORT/deactivate", null);
        refused(409, "fa.category_already_inactive", "maker", "POST", "fa/categories/SHORT/deactivate", null);
        refused(422, "fa.category_inactive", "maker", "POST", "fa/assets", ASSET.formatted("SHORT", "Van", "2026-01-15", "1000", "100", ""));
        ok("maker", "POST", "fa/categories/short/activate", null);
        assertEquals("Vehicles", ok("maker", "PUT", "fa/categories/VEH", json.formatted("VEH", "Vehicles", 60, "1500")).text("name"));
        assertTrue(get("fa/accounts").body().toString().contains("\"1500\""));
        assertEquals(2, get("fa/categories").body().size());
    }

    private void van() throws Exception {
        var van = created("fa/assets", ASSET.formatted("VEH", "Delivery van", "2026-11-20", "1200000", "0", ",'depreciationStartMonth':'2026-12-01'"));
        var path = "fa/assets/" + van.text("id");
        assertEquals(List.of("FA-000001", "maker", "Pending"), List.of(van.text("number"), van.text("changedBy"), van.text("status")));
        refused(422, "audit.maker_cannot_check", "maker", "POST", path + "/approve", null);
        refused(409, "fa.not_postable", "checker", "POST", path + "/post", null);
        // Corrected while it waits: it waits again, for someone else.
        var terms = "{'acquisitionDate':'2026-11-20','cost':%s,'fundingAccountCode':'2100','depreciationStartMonth':'2026-12-01'}";
        assertEquals(d("1"), ok("checker", "PUT", path + "/terms", terms.formatted("1")).number("cost"));
        refused(422, "audit.maker_cannot_check", "checker", "POST", path + "/approve", null);
        ok("maker", "PUT", path + "/terms", terms.formatted("1200000"));
        assertEquals(List.of("1500 1200000 0", "2100 0 1200000"), journalLines(approved(path).text("journalId")));
        refused(409, "fa.asset_posted", "maker", "PUT", path + "/terms", terms.formatted("5"));

        var schedule = get(path + "/schedule").body();
        assertEquals(60, schedule.size());
        assertEquals(20_000, schedule.get(0).get("charge").asInt());
        assertEquals(0, schedule.get(59).get("netBookValue").asInt());
        assertEquals(3, get(path + "/schedule?months=3").body().size());

        var preview = get("fa/depreciation-runs/preview?month=2026-12-01");
        assertEquals(d("20000"), preview.number("total"));
        assertNull(preview.text("id"));
        assertNull(preview.text("status"));
        assertEquals("2026-12-01", get("fa/depreciation-runs/preview?month=2026-12-01").text("month"));
        var run = run("2026-12-01");
        assertEquals(List.of("1590 0 20000", "6500 20000 0"), journalLines(run.text("journalId")));
        var listed = get("fa/depreciation-runs").body();
        assertEquals(List.of(1, 0), List.of(listed.size(), listed.get(0).get("lines").size())); // the list leaves the lines out
        assertEquals(1, get("fa/depreciation-runs/" + run.text("id")).body().get("lines").size());
        refused(422, "fa.run_out_of_sequence", "maker", "POST", "fa/depreciation-runs", "{'month':'2026-12-01'}");

        assertEquals("Mombasa", ok("maker", "POST", path + "/transfers", "{'date':'2026-12-15','toLocation':'Mombasa','reason':'New depot'}").text("location"));
        refused(400, "fa.transfer_invalid", "maker", "POST", path + "/transfers", "{'date':'2026-12-16','toLocation':'Mombasa'}");
        ok("maker", "PUT", path + "/details", "{'name':'Delivery van','location':'Kisumu'}");
        var moves = get(path + "/transfers").body();
        assertEquals(List.of(2, "Nairobi", "Kisumu"), List.of(moves.size(), moves.get(0).get("fromLocation").asString(), moves.get(1).get("toLocation").asString()));

        var sold = posted("fa/disposals", disposal(van.text("id"), "2026-12-31", "1100000"));
        assertEquals(d("-80000"), sold.number("gainOrLoss")); // worth 1,180,000, sold for 1,100,000
        assertEquals(List.of("1010 1100000 0", "1500 0 1200000", "1590 20000 0", "6590 80000 0"), journalLines(sold.text("journalId")));
        assertEquals("2026-12-31", get(path).text("disposedOn"));
        refused(422, "fa.asset_not_in_service", "maker", "POST", "fa/disposals", disposal(van.text("id"), "2026-12-31", "1"));
        assertEquals(0, get("fa/assets").body().size());
        assertEquals(1, get("fa/assets?includeDisposed=true&category=veh").body().size());

        for (var sql : List.of("UPDATE fa.assets SET cost = 1", "UPDATE fa.assets SET disposed_on = NULL", "DELETE FROM fa.assets", "UPDATE fa.depreciation_runs SET total = 1",
            "UPDATE fa.depreciation_run_lines SET amount = 1", "DELETE FROM fa.disposals", "UPDATE fa.asset_categories SET code = 'CAR' WHERE code = 'VEH'")) {
            assertTrue(sqlRefused(sql), sql);
        }
    }

    /** The approval stands, the refusal is kept on the record, and posting again after the cause is gone uses the same key. */
    private void refusedByTheLedger() throws Exception {
        var period = created("ledger/periods", "{'code':'2027-01','startDate':'2027-01-01','endDate':'2027-01-31'}").text("id");
        ok("checker", "POST", "ledger/periods/" + period + "/close", null);
        var truck = created("fa/assets", ASSET.formatted("SHORT", "Truck", "2027-01-15", "1000", "100", "")).text("id");
        var path = "fa/assets/" + truck;
        var approved = approved(path);
        assertEquals("Approved", approved.text("status"));
        assertNull(approved.text("journalId"));
        assertTrue(approved.text("postingError").contains("2027-01"), approved.text("postingError"));
        refused(422, "fa.posting_failed", "checker", "POST", path + "/post", null);
        assertNotNull(get(path).text("postingError"));
        ok("checker", "POST", "ledger/periods/" + period + "/reopen", null);
        // Two at once: the asset is locked, so it reaches the books once.
        try (var pool = Executors.newFixedThreadPool(2)) {
            Callable<Integer> post = () -> send("checker", "POST", path + "/post", null).status();
            var codes = pool.invokeAll(List.of(post, post)).stream().map(f -> f.resultNow()).sorted().toList();
            assertEquals(List.of(200, 409), codes);
        }
        assertNull(get(path).text("postingError"));
        assertEquals("1", scalar("SELECT count(*) FROM ledger.journal_entries WHERE idempotency_key = 'fa:fa.asset:" + truck.replace("-", "") + "'"));
        this.truck = truck;
    }

    private String truck;

    private void oneThingAtATime() throws Exception {
        assertEquals("2027-01-01", get("fa/depreciation-runs/preview?month=2027-01-01").text("month"));
        var run = created("fa/depreciation-runs", "{'month':'2027-01-01'}");
        assertEquals(d("128.57"), run.number("total"));
        refused(409, "fa.run_pending", "maker", "POST", "fa/disposals", disposal(truck, "2027-02-10", "0"));
        refused(409, "fa.run_pending", "maker", "POST", "fa/depreciation-runs", "{'month':'2027-02-01'}");
        assertEquals("Rejected", ok("checker", "POST", "fa/depreciation-runs/" + run.text("id") + "/reject", "{'remarks':'Not yet'}").text("status"));
        run("2027-01-01"); // a rejected run frees its month
        assertEquals(d("871.43"), get("fa/assets/" + truck).number("netBookValue"));
        refused(422, "fa.run_out_of_sequence", "maker", "POST", "fa/depreciation-runs", "{'month':'2027-03-01'}");

        // An impairment, then an addition: what is left is spread again over the months left.
        refused(400, "fa.adjustment_amount_invalid", "maker", "POST", "fa/adjustments", change(truck, "Impairment", "2027-02-01", "771.44", "6900"));
        refused(422, "fa.account_wrong_type", "maker", "POST", "fa/adjustments", change(truck, "Revaluation", "2027-02-01", "300", "1010"));
        refused(400, "fa.adjustment_date_invalid", "maker", "POST", "fa/adjustments", change(truck, "Revaluation", "2027-01-20", "300", "3200"));
        var impaired = posted("fa/adjustments", change(truck, "Impairment", "2027-02-01", "200", "6900"));
        assertEquals(List.of("1590 0 200", "6900 200 0"), journalLines(impaired.text("journalId")));
        assertEquals(d("95.24"), run("2027-02-01").number("total")); // (900 - 328.57) / 6

        var addition = created("fa/adjustments", change(truck, "Addition", "2027-03-01", "600", "2100"));
        refused(409, "fa.run_pending", "maker", "POST", "fa/depreciation-runs", "{'month':'2027-03-01'}");
        refused(409, "fa.adjustment_open", "maker", "POST", "fa/disposals", disposal(truck, "2027-03-01", "0"));
        refused(409, "fa.adjustment_open", "maker", "POST", "fa/adjustments", change(truck, "Addition", "2027-03-01", "1", "2100"));
        approved("fa/adjustments/" + addition.text("id"));
        assertEquals(d("1600"), get("fa/assets/" + truck).number("cost"));
        assertEquals(2, get("fa/adjustments?assetId=" + truck).body().size());
        assertEquals(0, get("fa/adjustments?assetId=" + java.util.UUID.randomUUID()).body().size());

        created("fa/disposals", disposal(truck, "2027-03-01", "0"));
        refused(409, "fa.disposal_open", "maker", "POST", "fa/disposals", disposal(truck, "2027-03-01", "0"));
        refused(409, "fa.disposal_open", "maker", "POST", "fa/adjustments", change(truck, "Addition", "2027-03-01", "1", "2100"));
        // The register and the ledger say the same.
        assertEquals(scalar("SELECT trim_scale(sum(cost)) FROM fa.assets WHERE journal_id IS NOT NULL AND disposed_on IS NULL"),
            scalar("SELECT trim_scale(sum(debit - credit)) FROM ledger.journal_lines WHERE account_code = '1500'"));
        assertEquals(scalar("SELECT trim_scale(sum(accumulated_depreciation)) FROM fa.assets WHERE journal_id IS NOT NULL AND disposed_on IS NULL"),
            scalar("SELECT trim_scale(sum(credit - debit)) FROM ledger.journal_lines WHERE account_code = '1590'"));
    }

    private void settingsAndNotices() throws Exception {
        assertTrue(ok("maker", "GET", "iam/settings", null).body().toString().contains("Approvals:Modules:fa:Records:depreciation_run"));
        var waiting = ok("checker", "GET", "iam/approvals", null).body().toString();
        assertTrue(waiting.contains("DSP-00000") && waiting.contains("/fa/disposals/"), waiting);
        assertEquals("404", String.valueOf(send("maker", "GET", "tax/obligations", null).status())); // a module that is off has no routes
    }
}
