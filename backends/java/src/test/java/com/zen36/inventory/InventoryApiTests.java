package com.zen36.inventory;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.security.CurrentUser.Caller;
import com.zen36.inventory.application.InventoryDtos.CreateStockDocumentRequest;
import com.zen36.inventory.application.InventoryDtos.StockDocumentLineRequest;
import com.zen36.inventory.application.StockService;
import com.zen36.inventory.contracts.InventoryCatalog;
import com.zen36.inventory.contracts.StockMovements;
import com.zen36.inventory.contracts.StockMovements.*;
import com.zen36.inventory.domain.StockDocumentKind;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import java.util.function.Supplier;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story for stock on the Java backend, same amounts, and what is refused, corrected, tried again and asked for by other modules. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,inv")
class InventoryApiTests extends ApiTest {

    private static final String DOCS = "inv/stock-documents";

    private Reply ok(String who, String method, String path, String json) throws Exception { return expect(200, who, method, path, json); }

    private Reply approve(String id) throws Exception { return ok("checker", "POST", DOCS + "/" + id + "/approve", "{'remarks':'ok'}"); }

    /** account: "" = none; to: the other warehouse of a transfer, "" = none. */
    private static String doc(String kind, String day, String warehouse, String to, String account, String reference, String quantity, String cost) {
        return "{'kind':'%s','date':'2026-12-%s','warehouseCode':'%s','toWarehouseCode':%s,'contraAccountCode':%s,'reference':'%s','lines':[{'itemCode':'INK','quantity':%s,'unitCost':%s}]}"
            .formatted(kind, day, warehouse, to.isEmpty() ? "null" : "'" + to + "'", account.isEmpty() ? "null" : "'" + account + "'", reference, quantity, cost);
    }

    private Reply posted(String json) throws Exception {
        var document = approve(created(DOCS, json).text("id"));
        assertNotNull(document.text("postedAt"), document.body().toString());
        return document;
    }

    private String stock(String warehouse) throws Exception {
        var rows = get("inv/balances?itemCode=ink&warehouseCode=" + warehouse + "&includeZero=true").body();
        assertEquals(1, rows.size());
        return d(rows.get(0).path("quantity").asString()).toPlainString() + " worth " + d(rows.get(0).path("value").asString()).toPlainString();
    }

    @Test
    void stock_from_receipt_to_count() throws Exception {
        accounts("1010 Asset", "1200 Asset", "2100 Liability", "3000 Equity", "4000 Income", "5300 Expense", "5900 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        setup();
        averageCost();
        correcting();
        refusedByTheLedger();
        otherModules();
        manyAtOnce();
        fixedInTheDatabase();
        everythingTogether();
    }

    private void setup() throws Exception {
        assertEquals("WH1", created("inv/warehouses", "{'code':'wh1','name':'Main store'}").text("code"));
        created("inv/warehouses", "{'code':'WH2','name':'Branch store'}");
        refused(409, "inv.warehouse_exists", "maker", "POST", "inv/warehouses", "{'code':'Wh1','name':'Again'}");
        refused(400, "inv.code_invalid", "maker", "POST", "inv/warehouses", "{'code':'W H','name':'Space'}");
        refused(400, "request.invalid", "maker", "POST", "inv/warehouses", "{'code':'','name':''}");
        refused(404, "inv.warehouse_not_found", "maker", "GET", "inv/warehouses/NONE", null);
        assertEquals("Branch", ok("maker", "PUT", "inv/warehouses/wh2", "{'name':'Branch','isActive':true}").text("name"));
        var item = "{'code':'%s','name':'Printer ink','unit':'pc','inventoryAccountCode':'%s','adjustmentAccountCode':'%s','reorderLevel':120}";
        created("inv/items", item.formatted("ink", "1200", "5900"));
        refused(409, "inv.item_exists", "maker", "POST", "inv/items", item.formatted("INK", "1200", "5900"));
        refused(422, "inv.account_wrong_type", "maker", "POST", "inv/items", item.formatted("X", "5900", "5900"));
        refused(422, "inv.account_not_found", "maker", "POST", "inv/items", item.formatted("X", "1200", "9999"));
        created("inv/items", item.formatted("OLD", "1200", "5900"));
        var old = "{'name':'Old ribbon','unit':'pc','isActive':false,'inventoryAccountCode':'1200','adjustmentAccountCode':'5900'}";
        assertFalse(ok("maker", "PUT", "inv/items/OLD", old).body().path("isActive").asBoolean());
        assertEquals(1, get("inv/items").body().size());
        assertEquals(2, get("inv/items?includeInactive=true").body().size());
        assertTrue(get("inv/accounts").body().toString().contains("\"1200\""));
        assertTrue(ok("maker", "GET", "iam/settings", null).body().path("warehouses").toString().contains("WH2"));
        assertTrue(get("iam/settings").body().path("settings").toString().contains("Approvals:Modules:inv:Records:receipt"));
    }

    private String opening;

    private void averageCost() throws Exception {
        var opened = posted(doc("Receipt", "01", "WH1", "", "3000", "OPEN", "100", "10"));
        opening = opened.text("id");
        assertEquals(List.of("SR-000001", "maker", "maker"), List.of(opened.text("number"), opened.text("createdBy"), opened.text("changedBy")));
        assertEquals(List.of("1200 1000 0", "3000 0 1000"), journalLines(opened.text("journalId")));
        posted(doc("Receipt", "02", "wh1", "", "2100", "LOT2", "50", "16"));
        assertEquals("150 worth 1800", stock("WH1"));
        assertEquals(d("12"), d(get("inv/balances").body().get(0).path("averageCost").asString()));

        var tooMuch = created(DOCS, doc("Issue", "03", "WH1", "", "5300", "", "151", "null")).text("id");
        refused(422, "inv.insufficient_stock", "checker", "POST", DOCS + "/" + tooMuch + "/approve", null);
        assertEquals("Pending", get(DOCS + "/" + tooMuch).text("status")); // taken back with the refusal
        refused(422, "audit.maker_cannot_check", "maker", "POST", DOCS + "/" + tooMuch + "/approve", null);
        assertEquals("Rejected", ok("checker", "POST", DOCS + "/" + tooMuch + "/reject", "{'remarks':'Too many'}").text("status"));

        var issue = posted(doc("Issue", "03", "WH1", "", "5300", "DEPT-IT", "30", "null"));
        assertEquals(List.of("1200 0 360", "5300 360 0"), journalLines(issue.text("journalId")));
        var transfer = posted(doc("Transfer", "04", "WH1", "WH2", "", "TRF", "20", "null"));
        assertNull(transfer.text("journalId"));
        assertEquals(List.of("100 worth 1200", "20 worth 240"), List.of(stock("WH1"), stock("WH2")));
        var count = posted(doc("Count", "05", "WH1", "", "", "STOCKTAKE", "95", "null"));
        assertEquals(List.of("1200 0 60", "5900 60 0"), journalLines(count.text("journalId")));
        assertEquals("95 worth 1140", stock("WH1"));
        assertEquals(d("-5"), count.body().path("lines").get(0).path("quantityChange").decimalValue().stripTrailingZeros());

        var reorder = get("inv/reorder").body();
        assertEquals(List.of("1", "INK", "115"), List.of("" + reorder.size(), reorder.get(0).path("itemCode").asString(), d(reorder.get(0).path("onHand").asString()).toPlainString()));
        var moves = get("inv/items/ink/moves").body();
        assertEquals(6, moves.size());
        assertEquals(opening, moves.get(0).path("documentId").asString());
        assertEquals(List.of("WH1", "WH2"), List.of(moves.get(3).path("warehouseCode").asString(), moves.get(4).path("warehouseCode").asString())); // out, then in
        assertEquals(1, get("inv/items/ink/moves?warehouseCode=wh2").body().size());
        assertEquals(2, get("inv/items/ink/moves?start=2026-12-02&end=2026-12-03").body().size());
        refused(404, "inv.item_not_found", "maker", "GET", "inv/items/NONE/moves", null);
        assertEquals(2, get(DOCS + "?kind=Receipt").body().size());
        assertEquals("STOCKTAKE", get(DOCS).body().get(0).path("reference").asString()); // newest first
        refused(422, "inv.back_dated", "checker", "POST", DOCS + "/" + created(DOCS, doc("Issue", "04", "WH1", "", "5300", "LATE", "1", "null")).text("id") + "/approve", null);

        refused(422, "inv.item_has_stock", "maker", "PUT", "inv/items/INK", "{'name':'Ink','unit':'pc','isActive':false,'inventoryAccountCode':'1200','adjustmentAccountCode':'5900'}");
        refused(422, "inv.item_has_stock", "maker", "PUT", "inv/items/INK", "{'name':'Ink','unit':'pc','isActive':true,'inventoryAccountCode':'1010','adjustmentAccountCode':'5900'}");
        refused(422, "inv.warehouse_has_stock", "maker", "PUT", "inv/warehouses/WH1", "{'name':'Main store','isActive':false}");
        ok("maker", "PUT", "inv/items/INK", "{'name':'Ink','unit':'pc','reorderLevel':10,'isActive':true,'inventoryAccountCode':'1200','adjustmentAccountCode':'5900'}");
        assertEquals(0, get("inv/reorder").body().size());
    }

    private void correcting() throws Exception {
        var wrong = created(DOCS, doc("Issue", "06", "WH1", "", "5300", "WRONG", "50", "null"));
        var path = DOCS + "/" + wrong.text("id");
        refused(422, "inv.kind_fixed", "maker", "PUT", path, doc("Count", "06", "WH1", "", "", "WRONG", "50", "null"));
        refused(422, "inv.account_wrong_type", "maker", "PUT", path, doc("Issue", "06", "WH1", "", "4000", "WRONG", "5", "null"));
        refused(400, "inv.unit_cost_not_allowed", "maker", "PUT", path, doc("Issue", "06", "WH1", "", "5300", "WRONG", "5", "3"));
        refused(422, "inv.item_inactive", "maker", "PUT", path, doc("Issue", "06", "WH1", "", "5300", "WRONG", "5", "null").replace("INK", "OLD"));
        var right = ok("checker", "PUT", path, doc("Issue", "06", "WH1", "", "5300", "RIGHT", "5", "null"));
        assertEquals(List.of(wrong.text("number"), "RIGHT", "Pending", "checker"), List.of(right.text("number"), right.text("reference"), right.text("status"), right.text("changedBy")));
        assertEquals(1, right.body().path("lines").size());
        refused(422, "audit.maker_cannot_check", "checker", "POST", path + "/approve", null);
        refused(409, "audit.changed_since_seen", "boss", "POST", path + "/approve", "{'changedAt':'" + wrong.text("changedAt") + "'}");
        // Two at once: the document is locked, so it goes out once.
        try (var pool = Executors.newFixedThreadPool(2)) {
            Callable<Integer> approve = () -> send("boss", "POST", path + "/approve", null).status();
            var codes = pool.invokeAll(List.of(approve, approve)).stream().map(f -> f.resultNow()).sorted().toList();
            assertEquals(200, codes.getFirst());
            assertTrue(codes.getLast() >= 400, codes.toString());
        }
        assertEquals("90 worth 1080", stock("WH1"));
        assertTrue(send("maker", "PUT", path, doc("Issue", "06", "WH1", "", "5300", "AGAIN", "6", "null")).status() >= 400);
        refused(409, "inv.not_postable", "checker", "POST", path + "/post", null);
        refused(404, "inv.document_not_found", "maker", "GET", DOCS + "/" + java.util.UUID.randomUUID(), null);

        // Every kind has its own permission.
        var service = context.getBean(StockService.class);
        var request = new CreateStockDocumentRequest(StockDocumentKind.Count, LocalDate.of(2026, 12, 7), "WH1", null, null, null, null,
            List.of(new StockDocumentLineRequest("INK", BigDecimal.ONE, null, null)), false);
        CurrentUser.set(new Caller("receiver", Set.of("inv.receipts.edit"), null, null));
        try {
            assertEquals("auth.permission_required", assertThrows(DomainException.class, () -> service.create(request)).error().code());
        } finally {
            CurrentUser.clear();
        }
        // And each its own approval setting; both show on the waiting list under the document's screen.
        created(DOCS, doc("Count", "06", "WH2", "", "", "WAITING", "19", "null"));
        var waiting = ok("checker", "GET", "iam/approvals", null).body().toString();
        assertTrue(waiting.contains("\"inv.count\"") && waiting.contains("/inv/stock-documents/"), waiting);
    }

    private void refusedByTheLedger() throws Exception {
        var period = created("ledger/periods", "{'code':'2027-01','startDate':'2027-01-01','endDate':'2027-01-31'}").text("id");
        ok("checker", "POST", "ledger/periods/" + period + "/close", null);
        var before = stock("WH2");
        var id = created(DOCS, doc("Receipt", "10", "WH2", "", "2100", "JAN", "10", "12").replace("2026-12-10", "2027-01-10")).text("id");
        var approved = approve(id);
        assertEquals("Approved", approved.text("status"));
        assertNull(approved.text("postedAt"));
        assertTrue(approved.text("postingError").contains("2027-01"), approved.text("postingError"));
        assertEquals(before, stock("WH2"));
        refused(422, "inv.posting_failed", "checker", "POST", DOCS + "/" + id + "/post", null);
        ok("checker", "POST", "ledger/periods/" + period + "/reopen", null);
        try (var pool = Executors.newFixedThreadPool(2)) {
            Callable<Integer> post = () -> send("checker", "POST", DOCS + "/" + id + "/post", null).status();
            assertEquals(List.of(200, 409), pool.invokeAll(List.of(post, post)).stream().map(f -> f.resultNow()).sorted().toList());
        }
        assertNull(get(DOCS + "/" + id).text("postingError"));
        assertEquals("30 worth 360", stock("WH2"));
        assertEquals("1", scalar("SELECT count(*) FROM ledger.journal_entries WHERE idempotency_key = 'inv:inv.receipt:" + id.replace("-", "") + "'"));
    }

    private static <T> T asBuyer(Supplier<T> work) { return CurrentUser.runAs("buyer.one", work); }

    private static void refused(String code, Supplier<?> work) { assertEquals(code, assertThrows(DomainException.class, () -> asBuyer(work)).error().code()); }

    private static BigDecimal n(String value) { return new BigDecimal(value); }

    /** What procurement and sales will ask for. */
    private void otherModules() throws Exception {
        var stock = context.getBean(StockMovements.class);
        var day = LocalDate.of(2027, 1, 12);
        var receive = new ReceiveStock(new Source("proc:grn:1", "proc", "buyer.two", "GRN-1"), day, "wh1", "2100", List.of(new ReceiveLine("ink", n("10"), n("22"), null)), "Paper Mills");
        var first = asBuyer(() -> stock.receive(receive));
        assertTrue(first.posted());
        var again = asBuyer(() -> stock.receive(receive));
        assertEquals(List.of(first.documentId(), first.number(), true), List.of(again.documentId(), again.number(), again.posted()));
        assertEquals(0, first.value().compareTo(again.value()));
        var receipt = get(DOCS + "/" + first.documentId());
        assertEquals(List.of("Approved", "buyer.two", "Approved in proc (GRN-1).", "From proc"),
            List.of(receipt.text("status"), receipt.text("verifiedBy"), receipt.text("verifierRemarks"), receipt.text("notes")));
        assertEquals("100 worth 1300", stock("WH1"));

        var issue = new IssueStock(new Source("sales:dn:1", "sales", "seller", "DN-1"), day, "WH1", "5300", List.of(new IssueLine("INK", n("20"))), "City School");
        assertTrue(asBuyer(() -> stock.issue(issue)).posted());
        assertEquals("80 worth 1040", stock("WH1"));
        refused("inv.source_invalid", () -> stock.issue(new IssueStock(receive.source(), day, "WH1", "5300", issue.lines(), null)));
        refused("inv.source_invalid", () -> stock.issue(new IssueStock(new Source("", "sales", "seller", "DN"), day, "WH1", "5300", issue.lines(), null)));
        refused("inv.insufficient_stock", () -> stock.issue(new IssueStock(new Source("sales:dn:2", "sales", "seller", "DN-2"), day, "WH1", "5300", List.of(new IssueLine("INK", n("900"))), null)));
        assertEquals("0", scalar("SELECT count(*) FROM inv.stock_documents WHERE source_key = 'sales:dn:2'"));

        // Back from the customer at the cost it left with; back to the supplier at average cost, who owes what they charged.
        var back = asBuyer(() -> stock.takeBack(new ReverseStock(new Source("sales:ret:1", "sales", "seller", "RET-1"), "sales:dn:1", day, "5300", List.of(new IssueLine("ink", n("5"))))));
        assertEquals(List.of("1200 65 0", "5300 0 65"), journalLines(get(DOCS + "/" + back.documentId()).text("journalId")));
        var sent = asBuyer(() -> stock.sendBack(new ReverseStock(new Source("proc:ret:1", "proc", "buyer.two", "RTS-1"), "proc:grn:1", day, "2100", List.of(new IssueLine("INK", n("4"))))));
        assertEquals(List.of("1200 0 52", "2100 88 0", "5900 0 36"), journalLines(get(DOCS + "/" + sent.documentId()).text("journalId")));
        refused("inv.source_invalid", () -> stock.sendBack(new ReverseStock(new Source("proc:ret:2", "proc", "b", "R"), "proc:grn:1", day, "2100", List.of(new IssueLine("INK", n("11"))))));
        refused("inv.source_invalid", () -> stock.takeBack(new ReverseStock(new Source("sales:ret:2", "sales", "s", "R"), "proc:grn:1", day, "5300", List.of(new IssueLine("INK", n("1"))))));

        // The same delivery asked for twice at the same moment moves stock once.
        var twice = new IssueStock(new Source("sales:dn:3", "sales", "seller", "DN-3"), day, "WH1", "5300", List.of(new IssueLine("INK", n("1"))), null);
        var outcomes = new ArrayList<String>();
        try (var pool = Executors.newFixedThreadPool(2)) {
            Callable<String> ask = () -> {
                try {
                    return asBuyer(() -> stock.issue(twice)).number();
                } catch (DomainException e) {
                    return e.error().code();
                }
            };
            pool.invokeAll(List.of(ask, ask)).forEach(f -> outcomes.add(f.resultNow()));
        }
        assertTrue(outcomes.stream().anyMatch(o -> o.startsWith("SI-")), outcomes.toString());
        assertTrue(outcomes.stream().allMatch(o -> o.startsWith("SI-") || o.equals("inv.source_race")), outcomes.toString());
        assertEquals("1", scalar("SELECT count(*) FROM inv.stock_documents WHERE source_key = 'sales:dn:3'"));
        assertEquals("80 worth 1040", stock("WH1"));

        var catalog = context.getBean(InventoryCatalog.class);
        assertEquals(List.of("INK"), catalog.items(List.of("ink", "NONE")).stream().map(InventoryCatalog.ItemInfo::code).toList());
        assertEquals("Main store", catalog.warehouse("wh1").name());
        assertNull(catalog.warehouse("NONE"));
        assertEquals(2, catalog.allItems().size());
        assertEquals(2, catalog.allWarehouses().size());
        assertEquals("80", catalog.onHand("WH1").getFirst().quantity().stripTrailingZeros().toPlainString());
    }

    /** Posting holds one database connection and needs a second one for the ledger: a full house must not wait for itself. */
    private void manyAtOnce() throws Exception {
        var stock = context.getBean(StockMovements.class);
        var asked = new ArrayList<Callable<Boolean>>();
        for (var i = 0; i < 20; i++) {
            var issue = new IssueStock(new Source("sales:busy:" + i, "sales", "seller", "BUSY-" + i), LocalDate.of(2027, 1, 13), "WH1", "5300", List.of(new IssueLine("INK", n("1"))), null);
            asked.add(() -> asBuyer(() -> stock.issue(issue)).posted());
        }
        var started = System.nanoTime();
        try (var pool = Executors.newFixedThreadPool(asked.size())) {
            for (var f : pool.invokeAll(asked)) {
                assertTrue(f.get());
            }
        }
        assertTrue(System.nanoTime() - started < 15_000_000_000L, "they waited for each other's connections");
        assertEquals("60 worth 780", stock("WH1"));
    }

    private void fixedInTheDatabase() throws Exception {
        assertTrue(sqlRefused("UPDATE inv.stock_documents SET date = '2026-01-01' WHERE reference = 'OPEN'"));
        assertTrue(sqlRefused("UPDATE inv.stock_document_lines SET quantity = 1"));
        assertTrue(sqlRefused("UPDATE inv.stock_moves SET quantity = 1"));
        assertTrue(sqlRefused("DELETE FROM inv.stock_moves"));
        assertTrue(sqlRefused("UPDATE inv.items SET code = 'INK2' WHERE code = 'INK'"));
        assertTrue(sqlRefused("DELETE FROM inv.items WHERE code = 'INK'"));
    }

    /** What the stores hold is what the stock account says, and what the stock card adds up to. */
    private void everythingTogether() throws Exception {
        assertEquals("t", scalar("SELECT (SELECT sum(value) FROM inv.stock_balances) = (SELECT sum(debit - credit) FROM ledger.journal_lines WHERE account_code = '1200')"));
        assertEquals("0", scalar("SELECT count(*) FROM inv.stock_balances b JOIN (SELECT item_id, warehouse_id, sum(quantity) AS quantity, sum(value) AS value FROM inv.stock_moves "
            + "GROUP BY item_id, warehouse_id) m USING (item_id, warehouse_id) WHERE b.quantity <> m.quantity OR b.value <> m.value"));
        assertEquals("2", scalar("SELECT count(*) FROM inv.stock_balances"));
        assertTrue(Integer.parseInt(scalar("SELECT count(*) FROM inv.audit_log WHERE entity_type = 'StockDocument'")) > 10);
    }
}
