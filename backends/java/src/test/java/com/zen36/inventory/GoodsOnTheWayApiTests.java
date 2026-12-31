package com.zen36.inventory;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.util.ArrayList;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;
import tools.jackson.databind.JsonNode;

/** The same story and amounts as GoodsOnTheWayApiTests of .NET: sent, received in parts and with differences, turned back. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,inv")
class GoodsOnTheWayApiTests extends ApiTest {

    private static final String DOCS = "inv/stock-documents";
    private static final String ARRIVALS = "inv/arrivals";
    private static final String LOAD = "{'itemCode':'SUGAR','quantity':40},{'itemCode':'MILK','quantity':15}";

    private static String transfer(int day, String to, boolean travels, String lines) {
        return "{'kind':'Transfer','date':'2026-12-%02d','warehouseCode':'MAIN','toWarehouseCode':'%s','travels':%s,'lines':[%s]}".formatted(day, to, travels, lines);
    }

    private static String arrival(String transfer, int day, String warehouse, String... lines) {
        return "{'transferId':'%s','date':'2026-12-%02d','warehouseCode':%s,'lines':[%s]}".formatted(transfer, day, warehouse == null ? "null" : "'" + warehouse + "'", String.join(",", lines));
    }

    private static String line(String item, int quantity, int missing, String batches) {
        return "{'itemCode':'%s','quantity':%d,'missing':%d%s}".formatted(item, quantity, missing, batches == null ? "" : ",'batches':[" + batches + "]");
    }

    private static String line(String item, int quantity, int missing) { return line(item, quantity, missing, null); }

    private static String joined(JsonNode rows, String... fields) {
        var all = new ArrayList<String>();
        rows.forEach(row -> all.add(String.join(" ", List.of(fields).stream()
            .map(f -> row.path(f).isNumber() ? d(row.path(f).asString()).toPlainString() : row.path(f).asString()).toList())));
        return String.join(", ", all);
    }

    private String stock(String item) throws Exception { return joined(get("inv/balances?itemCode=" + item).body(), "warehouseCode", "quantity", "value"); }

    private String way(String transfer) throws Exception {
        return joined(get("inv/on-the-way/" + transfer).body().path("lines"), "itemCode", "sent", "arrived", "missing", "waiting", "left");
    }

    private void bad(int status, String error, String path, String body) throws Exception { refused(status, error, "maker", "POST", path, body); }

    @Test
    void goodsAreSentReceivedWithDifferencesAndTurnedBack() throws Exception {
        accounts("1200 Asset", "3000 Equity", "5900 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        for (var code : List.of("MAIN", "SHOP", "DEPOT")) {
            created("inv/warehouses", "{'code':'%s','name':'%s'}".formatted(code, code));
        }
        for (var code : List.of("SUGAR", "MILK")) {
            created("inv/items", "{'code':'%s','name':'%s','unit':'pkt','inventoryAccountCode':'1200','adjustmentAccountCode':'5900','tracksBatches':%s}".formatted(code, code, code.equals("MILK")));
        }
        approve("checker", DOCS + "/" + created(DOCS, "{'kind':'Receipt','date':'2026-12-01','warehouseCode':'MAIN','contraAccountCode':'3000','lines':[{'itemCode':'SUGAR','quantity':100,'unitCost':150},"
            + "{'itemCode':'MILK','quantity':30,'unitCost':50,'batches':[{'batch':'A','expiryDate':'2027-01-10','quantity':10},{'batch':'B','expiryDate':'2027-02-10','quantity':20}]}]}").text("id"));

        bad(400, "inv.travels_invalid", DOCS, "{'kind':'Receipt','date':'2026-12-02','warehouseCode':'MAIN','contraAccountCode':'3000','travels':true,'lines':[{'itemCode':'SUGAR','quantity':1,'unitCost':1}]}");
        var sent = created(DOCS, transfer(2, "SHOP", true, LOAD)).text("id");
        bad(422, "inv.not_travelling", ARRIVALS, arrival(sent, 3, null, line("SUGAR", 1, 0))); // not approved: it did not leave
        var left = approve("checker", DOCS + "/" + sent).body();
        assertTrue(left.path("travels").asBoolean());
        assertTrue(left.path("journalId").isNull());
        assertEquals("IN-TRANSIT 40 6000, MAIN 60 9000", stock("SUGAR"));
        assertEquals("MILK 15 0 0 0 15, SUGAR 40 0 0 0 40", way(sent));
        assertEquals("6750", joined(get("inv/on-the-way").body(), "value"));

        // Nobody works with the goods while they are on the way.
        bad(422, "inv.warehouse_is_transit", DOCS, transfer(3, "IN-TRANSIT", false, LOAD));
        refused(422, "inv.warehouse_has_stock", "maker", "PUT", "inv/warehouses/IN-TRANSIT", "{'name':'x','isActive':false}");

        bad(422, "inv.arrival_too_early", ARRIVALS, arrival(sent, 1, null, line("SUGAR", 1, 0)));
        bad(422, "inv.arrival_too_much", ARRIVALS, arrival(sent, 3, null, line("SUGAR", 41, 0)));
        bad(422, "inv.arrival_warehouse", ARRIVALS, arrival(sent, 3, "DEPOT", line("SUGAR", 1, 0)));
        bad(400, "inv.arrival_invalid", ARRIVALS, arrival(sent, 3, null, line("MILK", 3, 0, "{'batch':'B','quantity':2,'missing':0}")));

        // First lorry: 30 of sugar in, 2 torn; of the milk batch B only. What is entered cannot be entered twice while it waits.
        var first = created(ARRIVALS, arrival(sent, 3, null, line("SUGAR", 30, 2), line("MILK", 4, 1, "{'batch':'B','quantity':4,'missing':1}")));
        assertEquals("SA-000001", first.text("number"));
        assertEquals("MILK 15 0 0 5 10, SUGAR 40 0 0 32 8", way(sent));
        bad(422, "inv.arrival_too_much", ARRIVALS, arrival(sent, 3, null, line("SUGAR", 9, 0)));
        assertEquals(422, send("maker", "POST", DOCS + "/" + first.text("id") + "/approve", "{}").status());
        var arrived = approve("checker", DOCS + "/" + first.text("id")).body();
        assertEquals(List.of(sent, left.path("number").asString()), List.of(arrived.path("transferId").asString(), arrived.path("reference").asString()));
        assertEquals("IN-TRANSIT 8 1200, MAIN 60 9000, SHOP 30 4500", stock("SUGAR"));
        assertEquals("IN-TRANSIT 10 500, MAIN 15 750, SHOP 4 200", stock("MILK"));
        assertEquals(List.of("1200 0 350", "5900 350 0"), journalLines(arrived.path("journalId").asString()));

        // The rest is turned back; the milk is batch A, taken by itself.
        var back = approve("checker", DOCS + "/" + created(ARRIVALS, arrival(sent, 5, "MAIN", line("SUGAR", 8, 0), line("MILK", 10, 0))).text("id")).body();
        assertTrue(back.path("journalId").isNull());
        assertEquals("MAIN 68 10200, SHOP 30 4500", stock("SUGAR"));
        assertEquals("A 10, B 15", joined(get("inv/batches?itemCode=MILK&warehouseCode=MAIN").body(), "batch", "quantity"));
        assertEquals(0, get("inv/on-the-way").body().size());
        assertEquals(2, get("inv/on-the-way/" + sent).body().path("arrivals").size());

        // A transfer without travelling is there at once, as before.
        approve("checker", DOCS + "/" + created(DOCS, transfer(6, "SHOP", false, "{'itemCode':'SUGAR','quantity':1}")).text("id"));
        assertEquals("MAIN 67 10050, SHOP 31 4650", stock("SUGAR"));
        assertTrue(sqlRefused("UPDATE inv.stock_document_lines SET missing = 5"));
        assertTrue(sqlRefused("UPDATE inv.warehouses SET is_transit = false"));
    }
}
