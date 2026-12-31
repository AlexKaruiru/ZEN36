package com.zen36.procurement;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.util.ArrayList;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;
import tools.jackson.databind.JsonNode;

/** ShipmentApiTests of .NET, same amounts: two orders in one container, papers, goods received from it, freight and duty, and what each item really cost. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,proc", "zen36.procurement.goods-received-not-invoiced-account-code=2150"})
class ShipmentApiTests extends ApiTest {

    private static final String SHIPMENTS = "proc/shipments";

    private static String file(String orders, String more) {
        return ("{'orderIds':[" + orders + "],'mode':'Sea','carrier':'Maersk Tema','transportNumber':'BL-778','containers':'MSKU1234567','port':'Mombasa','agent':'Bahari Clearing',"
            + "'departedOn':'2026-11-02','expectedOn':'2026-11-28','papers':[{'kind':'Bill of lading','number':'BL-778','receivedOn':'2026-11-10'},{'kind':'Certificate of conformity'}],"
            + "'costs':[{'description':'Sea freight','amount':20000,'basis':'Value'},{'description':'Import duty','amount':30000,'basis':'Value'}]" + more + "}");
    }

    private static String q(String id) { return "'" + id + "'"; }

    private static String plain(JsonNode node, String field) { return node.path(field).decimalValue().stripTrailingZeros().toPlainString(); }

    private String order(String item, int quantity, int price) throws Exception {
        return created("proc/purchase-orders", "{'supplierCode':'S1','orderDate':'2026-11-01','warehouseCode':'MAIN','lines':[{'itemCode':'%s','description':'%s','quantity':%d,'unitPrice':%d}]}"
            .formatted(item, item, quantity, price)).text("id");
    }

    private static String receipt(String order, int quantity, String more) {
        return "{'orderId':'%s','date':'2026-12-04','lines':[{'lineNo':1,'quantity':%d}]%s}".formatted(order, quantity, more);
    }

    private static String costs(String... receipts) {
        return "{'receiptIds':[%s],'date':'2026-12-08','reference':'BL-778','costs':[{'description':'Sea freight','amount':21000,'basis':'Value'},{'description':'Import duty','amount':32000,'basis':'Value'}]}"
            .formatted(String.join(",", List.of(receipts).stream().map(ShipmentApiTests::q).toList()));
    }

    @Test
    void a_container_from_order_to_landed_cost() throws Exception {
        tradingSetup();
        for (var item : List.of("TV", "CABLE")) {
            created("inv/items", "{'code':'%s','name':'%s','unit':'pcs','inventoryAccountCode':'1200','adjustmentAccountCode':'5900'}".formatted(item, item));
        }
        var tv = order("TV", 10, 30000);
        var cable = order("CABLE", 100, 200);
        refused(422, "proc.order_not_open", "maker", "POST", SHIPMENTS, file(q(tv), "")); // waits for approval: not on its way yet
        approve("checker", "proc/purchase-orders/" + tv);
        approve("checker", "proc/purchase-orders/" + cable);
        refused(400, "proc.shipment_orders", "maker", "POST", SHIPMENTS, file("", ""));
        refused(400, "proc.shipment_dates", "maker", "POST", SHIPMENTS, file(q(tv), ",'arrivedOn':'2026-11-01'"));
        var made = created(SHIPMENTS, file(q(tv), ""));
        var path = SHIPMENTS + "/" + made.text("id");
        assertEquals(List.of("SHP-000001", "OnTheWay", "50000", "0"), List.of(made.text("number"), made.text("state"), plain(made.body(), "expectedCosts"), plain(made.body(), "actualCosts")));
        assertEquals(1, get(SHIPMENTS).body().get(0).path("papersMissing").asInt());

        // Goods of an order that is not on it cannot come with it.
        var with = ",'shipmentId':'" + made.text("id") + "'";
        refused(422, "proc.order_not_on_shipment", "maker", "POST", "proc/goods-receipts", receipt(cable, 100, with));
        var both = q(tv) + "," + q(cable);
        var seen = ",'revision':" + made.body().path("revision").asInt();
        var changed = expect(200, "maker", "PUT", path, file(both, seen + ",'arrivedOn':'2026-11-30','freeUntil':'2026-12-06'"));
        assertEquals("Arrived 2", changed.text("state") + " " + changed.body().path("orders").size());
        refused(409, "proc.shipment_changed", "maker", "PUT", path, file(q(tv), seen));

        var first = created("proc/goods-receipts", receipt(tv, 10, with));
        assertEquals("SHP-000001", first.text("shipmentNumber"));
        refused(422, "proc.shipment_unfinished", "maker", "POST", path + "/close", null);
        approve("checker", "proc/goods-receipts/" + first.text("id"));
        var second = created("proc/goods-receipts", receipt(cable, 100, with));
        approve("checker", "proc/goods-receipts/" + second.text("id"));
        refused(422, "proc.shipment_order_received", "maker", "PUT", path, file(q(cable), ""));

        // Goods that came some other way do not share the costs of this container.
        var more = order("TV", 1, 30000);
        approve("checker", "proc/purchase-orders/" + more);
        var other = created("proc/goods-receipts", receipt(more, 1, ""));
        approve("checker", "proc/goods-receipts/" + other.text("id"));
        refused(422, "proc.landed_cost_one_shipment", "maker", "POST", "proc/landed-costs", costs(first.text("id"), other.text("id")));
        var landed = created("proc/landed-costs", costs(first.text("id"), second.text("id")));
        refused(422, "proc.shipment_unfinished", "maker", "POST", path + "/close", null);
        approve("checker", "proc/landed-costs/" + landed.text("id"));

        var done = expect(200, "maker", "PUT", path, file(both, ",'arrivedOn':'2026-11-30','freeUntil':'2026-12-06','clearedOn':'2026-12-03'"));
        assertEquals("Cleared 50000 53000", done.text("state") + " " + plain(done.body(), "expectedCosts") + " " + plain(done.body(), "actualCosts"));
        var items = new ArrayList<String>();
        done.body().path("items").forEach(i -> items.add(String.join(" ", i.path("itemCode").asString(), plain(i, "quantity"), plain(i, "value"), plain(i, "share"), plain(i, "unitCost"),
            plain(i, "landedUnitCost"))));
        assertEquals(List.of("CABLE 100 20000 3312.5 200 233.125", "TV 10 300000 49687.5 30000 34968.75"), items);
        assertEquals("GRN-000001 LC-000001", done.body().path("receipts").get(0).path("receiptNumber").asString() + " " + done.body().path("landedCosts").get(0).path("number").asString());

        // Fewer papers and costs than before: the rows that are left over go.
        var fewer = expect(200, "maker", "PUT", path, "{'orderIds':[" + both + "],'mode':'Air','papers':[{'kind':'Air waybill'}]}");
        assertEquals("1 0", fewer.body().path("papers").size() + " " + fewer.body().path("costs").size());

        // Closed: nothing changes until it is opened again, such as for a late bill.
        assertEquals("Closed", expect(200, "maker", "POST", path + "/close", null).text("state"));
        refused(409, "proc.shipment_closed", "maker", "PUT", path, file(both, ""));
        refused(409, "proc.shipment_closed", "maker", "POST", "proc/landed-costs", costs(first.text("id"), second.text("id")));
        assertTrue(sqlRefused("UPDATE proc.shipment_papers SET kind = 'x'"));
        assertTrue(sqlRefused("DELETE FROM proc.shipments"));
        assertEquals("Preparing", expect(200, "maker", "POST", path + "/reopen", null).text("state"));
        refused(409, "proc.shipment_not_closed", "maker", "POST", path + "/reopen", null);
    }
}
