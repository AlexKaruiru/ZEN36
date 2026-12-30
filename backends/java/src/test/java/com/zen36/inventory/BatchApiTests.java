package com.zen36.inventory;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.util.ArrayList;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;
import tools.jackson.databind.JsonNode;

/** The same story as BatchApiTests of .NET: batches from the supplier, through stock, to the customer and back. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,pos,proc,sales", "zen36.procurement.goods-received-not-invoiced-account-code=2150",
    "zen36.sales.cost-of-sales-account-code=5100"})
class BatchApiTests extends ApiTest {

    private static final String DOCS = "inv/stock-documents";

    private static String b(String batch, String expiry, int quantity) {
        return "{'batch':'%s','expiryDate':%s,'quantity':%d}".formatted(batch, expiry == null ? "null" : "'" + expiry + "'", quantity);
    }

    private static String item(String code, boolean tracksBatches) {
        return "{'code':'%s','name':'%s','unit':'pkt','inventoryAccountCode':'1200','adjustmentAccountCode':'5900','tracksBatches':%s}".formatted(code, code, tracksBatches);
    }

    private static String doc(String kind, int day, int quantity, String... batches) { return doc("MILK", kind, day, quantity, batches); }

    private static String doc(String item, String kind, int day, int quantity, String... batches) {
        return "{'kind':'%s','date':'2026-12-%02d','warehouseCode':'MAIN',%s'lines':[{'itemCode':'%s','quantity':%d%s%s}]}".formatted(kind, day,
            switch (kind) { case "Receipt" -> "'contraAccountCode':'3000',"; case "Issue" -> "'contraAccountCode':'5900',"; case "Transfer" -> "'toWarehouseCode':'SHOP',"; default -> ""; },
            item, quantity, kind.equals("Receipt") ? ",'unitCost':50" : "", batches.length == 0 ? "" : ",'batches':[" + String.join(",", batches) + "]");
    }

    private void bad(int status, String error, String body) throws Exception { refused(status, error, "maker", "POST", DOCS, body); }

    private String moved(String body) throws Exception { return taken(approve("checker", DOCS + "/" + created(DOCS, body).text("id")).body()); }

    private static String taken(JsonNode document) { return text(document.path("lines").get(0).path("batches")); }

    private static String text(JsonNode batches) {
        var all = new ArrayList<String>();
        batches.forEach(b -> all.add(b.path("batch").asString() + " " + b.path("quantity").decimalValue().stripTrailingZeros().toPlainString()));
        return String.join(", ", all);
    }

    private String held(String warehouse) throws Exception { return text(get("inv/batches?itemCode=milk&warehouseCode=" + warehouse).body()); }

    @Test
    void whatExpiresFirstGoesFirstAndABatchIsTracedFromSupplierToCustomer() throws Exception {
        tradingSetup();
        accounts("1010 Asset", "3000 Equity");
        created("inv/warehouses", "{'code':'SHOP','name':'Shop'}");
        assertTrue(created("inv/items", item("MILK", true)).body().path("tracksBatches").asBoolean());
        created("inv/items", item("CUP", false));

        bad(400, "inv.batches_required", doc("Receipt", 1, 10));
        bad(400, "inv.batches_invalid", doc("Receipt", 1, 10, b("A1", "2099-01-31", 9)));
        bad(400, "inv.batches_invalid", doc("Receipt", 1, 10, b("A1", "2099-01-31", 5), b("a1 ", "2099-01-31", 5)));
        bad(400, "inv.batches_not_allowed", doc("CUP", "Receipt", 1, 10, b("A1", "2099-01-31", 10)));
        bad(422, "inv.batch_already_expired", doc("Receipt", 1, 10, b("A1", "2026-11-30", 10)));

        // OLD expires on the 10th; a waiting document gets other batches before it is approved.
        var waiting = DOCS + "/" + created(DOCS, doc("Receipt", 1, 5, b("WRONG", null, 5))).text("id");
        expect(200, "maker", "PUT", waiting, doc("Receipt", 1, 30, b("new", "2099-06-30", 20), b("old", "2026-12-10", 10)));
        assertEquals("OLD 10, NEW 20", taken(approve("checker", waiting).body()));
        bad(422, "inv.batch_expiry_differs", doc("Receipt", 2, 1, b("NEW", "2099-07-31", 1)));
        moved(doc("Receipt", 2, 7, b("KEEPS", null, 7)));
        assertEquals("OLD 10, NEW 20, KEEPS 7", held("MAIN"));
        var same = "{'name':'Milk','unit':'pkt','isActive':true,'inventoryAccountCode':'1200','adjustmentAccountCode':'5900'%s}";
        refused(422, "inv.item_has_stock", "maker", "PUT", "inv/items/MILK", same.formatted(",'tracksBatches':false"));
        assertTrue(expect(200, "maker", "PUT", "inv/items/MILK", same.formatted("")).body().path("tracksBatches").asBoolean());

        // First expired, first out; after the 10th OLD stays behind, unless it is named.
        assertEquals("OLD 4", moved(doc("Issue", 10, 4)));
        assertEquals("NEW 3", moved(doc("Transfer", 11, 3)));
        assertEquals("NEW 3", held("SHOP"));
        refused(422, "inv.rest_expired", "checker", "POST", DOCS + "/" + created(DOCS, doc("Issue", 11, 25)).text("id") + "/approve", "{}");
        refused(422, "inv.batch_short", "checker", "POST", DOCS + "/" + created(DOCS, doc("Issue", 11, 7, b("OLD", null, 7))).text("id") + "/approve", "{}");
        moved(doc("Issue", 11, 5, b("OLD", null, 5)));
        var expired = get("inv/batches?expiringInDays=0").body();
        assertEquals("OLD 1", text(expired));
        assertTrue(expired.get(0).path("daysLeft").asInt() < 0);
        assertEquals(50, expired.get(0).path("value").asInt());

        // Counted: the last OLD is gone, one NEW too many, and a batch nobody knew.
        moved(doc("Count", 12, 27, b("NEW", "2099-06-30", 18), b("KEEPS", null, 7), b("FOUND", "2099-05-31", 2)));
        assertEquals("FOUND 2, NEW 18, KEEPS 7", held("MAIN"));
        moved(doc("Issue", 12, 27));
        boughtAndSold();

        moved(doc("Receipt", 17, 9, b("SHORT", "2026-12-18", 9)));
        created("pos/tills", "{'code':'T1','name':'Front','warehouseCode':'MAIN','cashAccountCode':'1010'}");
        for (var offered : get("pos/tills/T1/catalog").body().path("items")) {
            assertEquals(offered.path("code").asString().equals("MILK") ? 22 : 0, offered.path("quantity").asInt()); // what has expired is not offered
        }

        assertTrue(sqlRefused("UPDATE inv.stock_batches SET expiry_date = '2099-12-31' WHERE code = 'SHORT'"));
        assertTrue(sqlRefused("DELETE FROM inv.batch_moves"));
        assertTrue(sqlRefused("DELETE FROM inv.stock_document_line_batches"));
        assertEquals("0", scalar("SELECT count(*) FROM inv.stock_balances s JOIN inv.items i ON i.id = s.item_id AND i.tracks_batches"
            + " WHERE s.quantity <> (SELECT coalesce(sum(b.quantity), 0) FROM inv.batch_balances b WHERE b.item_id = s.item_id AND b.warehouse_id = s.warehouse_id)"
            + " OR s.quantity <> (SELECT coalesce(sum(m.quantity), 0) FROM inv.batch_moves m WHERE m.item_id = s.item_id AND m.warehouse_id = s.warehouse_id)"));
    }

    private void boughtAndSold() throws Exception {
        var supplier = get("proc/choices").body().path("suppliers").get(0);
        var order = created("proc/purchase-orders", "{'supplierCode':'%s','orderDate':'2026-12-13','warehouseCode':'MAIN','lines':[{'itemCode':'MILK','description':'Milk','quantity':40,'unitPrice':60}]}"
            .formatted(supplier.path("code").asString())).text("id");
        approve("checker", "proc/purchase-orders/" + order);
        var goods = "{'orderId':'" + order + "','date':'2026-12-13','lines':[{'lineNo':1,'quantity':40%s}]}";
        refused(400, "inv.batches_required", "maker", "POST", "proc/goods-receipts", goods.formatted(""));
        refused(422, "inv.batch_expiry_differs", "maker", "POST", "proc/goods-receipts", goods.formatted(",'batches':[" + b("NEW", "2099-01-01", 40) + "]"));
        var receipt = approve("checker", "proc/goods-receipts/"
            + created("proc/goods-receipts", goods.formatted(",'batches':[" + b("LATE", "2099-12-31", 25) + "," + b("SOON", "2099-02-28", 15) + "]")).text("id")).body();
        assertEquals("SOON 15, LATE 25", taken(receipt));
        assertTrue(receipt.path("postingError").isNull(), receipt.toString());
        approve("checker", "proc/returns/" + created("proc/returns", "{'receiptId':'%s','date':'2026-12-14','reason':'Leaking','lines':[{'lineNo':1,'quantity':5}]}"
            .formatted(receipt.path("id").asString())).text("id"));
        assertEquals("SOON 15, LATE 20", held("MAIN"));

        var customer = get("sales/choices").body().path("customers").get(0);
        var sale = created("sales/sales-orders", "{'customerCode':'%s','orderDate':'2026-12-15','warehouseCode':'MAIN','lines':[{'itemCode':'MILK','incomeAccountCode':'4000','description':'Milk','quantity':20,'unitPrice':80}]}"
            .formatted(customer.path("code").asString())).text("id");
        approve("checker", "sales/sales-orders/" + sale);
        var delivery = approve("checker", "sales/deliveries/" + created("sales/deliveries", "{'orderId':'%s','date':'2026-12-15','lines':[{'lineNo':1,'quantity':20}]}".formatted(sale)).text("id"));
        assertEquals("LATE 15", held("MAIN"), delivery.toString());
        comesBack(delivery.text("id"), 4, "LATE 19");
        comesBack(delivery.text("id"), 3, "SOON 2, LATE 20"); // to the batches it left from, never more than left

        var trail = new ArrayList<String>();
        get("inv/batch-moves?itemCode=milk&batch=soon").body()
            .forEach(m -> trail.add(m.path("kind").asString() + " " + m.path("quantity").asInt() + " " + m.path("party").asString() + " " + m.path("reference").asString().substring(0, 3)));
        assertEquals(List.of("Receipt 15 " + supplier.path("name").asString() + " GRN", "Issue -15 " + customer.path("name").asString() + " DN-", "Receipt 2 " + customer.path("name").asString() + " SRT"), trail);
        refused(404, "inv.batch_not_found", "maker", "GET", "inv/batch-moves?itemCode=milk&batch=nope", null);
    }

    private void comesBack(String delivery, int quantity, String after) throws Exception {
        approve("checker", "sales/returns/" + created("sales/returns", "{'deliveryId':'%s','date':'2026-12-16','reason':'Too many','lines':[{'lineNo':1,'quantity':%d,'toStock':true}]}"
            .formatted(delivery, quantity)).text("id"));
        assertEquals(after, held("MAIN"));
    }
}
