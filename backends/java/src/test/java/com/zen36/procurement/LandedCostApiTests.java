package com.zen36.procurement;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;
import tools.jackson.databind.JsonNode;

/** LandedCostApiTests of .NET, same amounts: what is still here becomes dearer, the rest is a cost, and the account of the agent's bill is credited with all of it. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,proc", "zen36.procurement.goods-received-not-invoiced-account-code=2150"})
class LandedCostApiTests extends ApiTest {

    private static final String LANDED = "proc/landed-costs";
    private static final String COSTS = "{'description':'Sea freight','amount':21000,'basis':'Weight'},{'description':'Import duty','amount':32000,'basis':'Value'},"
        + "{'description':'Inspection of the sets','amount':1000,'basis':'Quantity','itemCode':'tv'}";

    private static String costs(String receiptId, String day, String costs) {
        return "{'receiptIds':['%s'],'date':'2026-12-%s','reference':'BL-778','costs':[%s]}".formatted(receiptId, day, costs);
    }

    private static List<String> shares(JsonNode items) {
        var rows = new ArrayList<String>();
        items.forEach(i -> rows.add(i.path("itemCode").asString() + " " + plain(i, "share") + " " + plain(i, "unitCost") + " " + plain(i, "landedUnitCost")));
        return rows;
    }

    private static String plain(JsonNode node, String field) { return node.path(field).decimalValue().stripTrailingZeros().toPlainString(); }

    private String stock(String item) throws Exception {
        var row = get("inv/balances?itemCode=" + item + "&includeZero=true").body().get(0);
        return plain(row, "quantity") + " worth " + plain(row, "value");
    }

    private Reply issue(String day, String quantity) throws Exception {
        return approve("checker", "inv/stock-documents/" + created("inv/stock-documents",
            "{'kind':'Issue','date':'2026-12-%s','warehouseCode':'MAIN','contraAccountCode':'5100','lines':[{'itemCode':'TV','quantity':%s}]}".formatted(day, quantity)).text("id"));
    }

    private String received() throws Exception {
        var order = created("proc/purchase-orders", "{'supplierCode':'S1','orderDate':'2026-12-01','warehouseCode':'MAIN','lines':["
            + "{'itemCode':'TV','description':'Television','quantity':10,'unitPrice':30000},{'itemCode':'CABLE','description':'Cable','quantity':100,'unitPrice':200}]}").text("id");
        approve("checker", "proc/purchase-orders/" + order);
        return created("proc/goods-receipts", "{'orderId':'%s','date':'2026-12-05','lines':[{'lineNo':1,'quantity':10},{'lineNo':2,'quantity':100}]}".formatted(order)).text("id");
    }

    @Test
    void freight_and_duty_make_the_goods_still_here_dearer() throws Exception {
        tradingSetup();
        for (var item : List.of("TV 10", "CABLE 0.5")) {
            var p = item.split(" ");
            assertEquals(d(p[1]), created("inv/items", "{'code':'%s','name':'%s','unit':'pcs','inventoryAccountCode':'1200','adjustmentAccountCode':'5900','weight':%s}".formatted(p[0], p[0], p[1]))
                .number("weight"));
        }
        refused(400, "inv.weight_invalid", "maker", "POST", "inv/items", "{'code':'X','name':'X','unit':'pcs','inventoryAccountCode':'1200','adjustmentAccountCode':'5900','weight':0}");
        var receipt = received();
        refused(422, "proc.nothing_in_stock_of", "maker", "POST", LANDED, costs(receipt, "10", COSTS)); // not received yet
        approve("checker", "proc/goods-receipts/" + receipt);

        // Four sets are gone before the agent sends the bill; stock moved after the date of the costs.
        issue("12", "4");
        refused(400, "inv.cost_change_invalid", "maker", "POST", "inv/stock-documents",
            "{'kind':'CostChange','date':'2026-12-12','warehouseCode':'MAIN','contraAccountCode':'2150','lines':[{'itemCode':'TV','quantity':4}]}");
        refused(400, "proc.landed_cost_too_early", "maker", "POST", LANDED, costs(receipt, "04", COSTS));
        refused(400, "proc.cost_invalid", "maker", "POST", LANDED, costs(receipt, "10", "{'description':'Freight','amount':0.001,'basis':'Value'}"));
        refused(422, "proc.cost_item_not_received", "maker", "POST", LANDED, costs(receipt, "10", "{'description':'Freight','amount':1,'basis':'Value','itemCode':'RADIO'}"));

        var preview = expect(200, "maker", "POST", LANDED + "/preview", costs(receipt, "10", COSTS));
        var landed = created(LANDED, costs(receipt, "10", COSTS));
        assertEquals(List.of("CABLE 9000 200 290", "TV 45000 30000 34500"), shares(preview.body()));
        assertEquals(shares(preview.body()), shares(landed.body().path("items")));
        assertEquals("LC-000001", landed.text("number"));
        assertEquals("6 worth 180000", stock("TV")); // waits for approval

        var path = LANDED + "/" + landed.text("id");
        refused(422, "audit.maker_cannot_check", "maker", "POST", path + "/approve", "{}");
        var done = approve("checker", path);
        assertNull(done.text("postingError"));
        assertEquals(List.of(d("54000"), d("36000")), List.of(done.number("total"), done.number("inStock")));
        assertEquals("6 worth 207000", stock("TV"));
        assertEquals("100 worth 29000", stock("CABLE"));
        assertEquals(List.of("1200 36000 0", "2150 0 54000", "5900 18000 0"),
            journalLines(scalar("SELECT id FROM ledger.journal_entries WHERE reference = '" + done.text("stockDocumentNumber") + "'")));
        refused(409, "proc.not_postable", "checker", "POST", path + "/post", null);
        assertEquals(1, get(LANDED).body().size());
        assertTrue(sqlRefused("UPDATE proc.landed_cost_items SET share = 1"));

        // The stock card shows it as value without quantity.
        var added = new ArrayList<String>();
        get("inv/items/TV/moves").body().forEach(m -> {
            if ("CostChange".equals(m.path("kind").asString())) {
                added.add(plain(m, "quantity") + " " + plain(m, "value"));
            }
        });
        assertEquals(List.of("0 27000"), added);
        // The rest leaves at the new cost, to the last cent.
        assertEquals(new BigDecimal("207000"), new BigDecimal(issue("20", "6").number("totalValue").toPlainString()));
    }
}
