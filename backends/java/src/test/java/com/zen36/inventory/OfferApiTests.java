package com.zen36.inventory;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The same story as OfferApiTests of .NET: an offer from its approval to the receipt, before tax, and gone the moment it is stopped. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,inv,pos")
class OfferApiTests extends ApiTest {

    private String shift;

    /** more: quantity, items, groups. */
    private static String offer(String name, String kind, String value, String more) {
        return "{'name':'%s','kind':'%s','value':%s,'firstDay':'2020-01-01','lastDay':'2099-12-31'%s}".formatted(name, kind, value, more);
    }

    private Reply sell(String reference) throws Exception {
        return created("pos/sales", ("{'shiftId':'%s','clientReference':'%s','payments':[{'methodCode':'CASH','amount':200}],'lines':["
            + "{'itemCode':'CRISPS','description':'Crisps','quantity':2,'unitPrice':50,'taxCode':'V16'},"
            + "{'itemCode':'NUTS','description':'Nuts','quantity':1,'unitPrice':35,'taxCode':'V16'},"
            + "{'itemCode':'BREAD','description':'Bread','quantity':1,'unitPrice':60,'taxCode':'V16'}]}").formatted(shift, reference));
    }

    @Test
    void anOfferRunsOnceApprovedAndComesOffTheReceiptBeforeTax() throws Exception {
        tradingSetup();
        accounts("1010 Asset");
        created("inv/warehouses", "{'code':'SHOP','name':'Shop'}");
        created("inv/item-groups", "{'code':'SNACKS','name':'Snacks'}");
        for (var item : new String[][] {{"CRISPS", "50", ",'groupCode':'SNACKS'"}, {"NUTS", "35", ",'groupCode':'SNACKS'"}, {"BREAD", "60", ""}}) {
            created("inv/items", "{'code':'%s','name':'%s','unit':'pc','inventoryAccountCode':'1200','adjustmentAccountCode':'5900','price':%s,'taxCode':'V16'%s}"
                .formatted(item[0], item[0], item[1], item[2]));
        }
        created("pos/payment-methods", "{'code':'CASH','name':'Cash','kind':'Cash'}");
        created("pos/tills", "{'code':'T1','name':'Front','warehouseCode':'SHOP','cashAccountCode':'1010'}");
        shift = created("pos/shifts", "{'tillCode':'T1','cashier':'maker','openingFloat':0}").text("id");

        refused(400, "inv.offer_value_invalid", "maker", "POST", "inv/offers", offer("Three", "SetPrice", "100", ""));
        refused(400, "inv.offer_value_invalid", "maker", "POST", "inv/offers", offer("Too much", "PercentOff", "101", ""));
        refused(400, "inv.offer_time_invalid", "maker", "POST", "inv/offers", offer("Hours", "PercentOff", "10", ",'from':'17:00:00','to':'17:00:00'"));
        refused(404, "inv.group_not_found", "maker", "POST", "inv/offers", offer("Three", "SetPrice", "100", ",'quantity':3,'groups':['TOYS']"));
        refused(404, "inv.item_not_found", "maker", "POST", "inv/offers", offer("Three", "SetPrice", "100", ",'quantity':3,'items':['GHOST']"));

        var three = created("inv/offers", offer("Three snacks for 100", "SetPrice", "100", ",'quantity':3,'groups':['snacks']"));
        var path = "inv/offers/" + three.text("id");
        assertEquals("OFF-000001 Waiting 7", three.text("code") + " " + three.text("state") + " " + three.body().path("days").size());
        assertEquals(d("195"), sell("a").number("total")); // not approved yet
        refused(422, "audit.maker_cannot_check", "maker", "POST", path + "/approve", null);
        assertEquals("Running", expect(200, "checker", "POST", path + "/approve", null).text("state"));

        var sale = sell("b");
        assertEquals(d("160"), sale.number("total"));
        assertEquals("CRISPS 25.93 74.07 OFF-000001 Three snacks for 100,NUTS 9.07 25.93 OFF-000001 Three snacks for 100,BREAD 0 60",
            scalar("SELECT string_agg(concat_ws(' ', item_code, trim_scale(discount), trim_scale(net + tax), offer_code, offer_name), ',' ORDER BY line_no) FROM pos.sale_lines WHERE sale_id = '"
                + sale.text("id") + "'"));
        assertEquals("t", scalar("SELECT bool_and(tax > 0) FROM pos.sale_lines"));

        var catalog = get("pos/tills/T1/catalog").body();
        assertEquals("SetPrice SNACKS 180", catalog.path("offers").get(0).path("kind").asString() + " " + catalog.path("offers").get(0).path("groups").get(0).asString() + " "
            + catalog.path("utcOffset").asInt());

        // Corrected: it waits again, and the receipts keep what they had. Its item list is changed row by row.
        var corrected = expect(200, "maker", "PUT", path, offer("Bread for less", "AmountOff", "10", ",'items':['bread','NUTS'],'groups':['SNACKS']"));
        assertEquals("Waiting 2", corrected.text("state") + " " + corrected.body().path("items").size());
        assertEquals(d("195"), sell("c").number("total"));
        expect(200, "checker", "POST", path + "/approve", null);
        assertEquals(d("155"), sell("d").number("total"));

        assertEquals("Stopped", expect(200, "maker", "POST", path + "/stop", null).text("state"));
        refused(422, "inv.offer_not_running", "maker", "POST", path + "/stop", null);
        refused(422, "inv.offer_stopped", "maker", "PUT", path, offer("Again", "PercentOff", "5", ""));
        assertEquals(d("195"), sell("e").number("total"));
        assertTrue(sqlRefused("UPDATE inv.offers SET stopped_at = NULL, stopped_by = NULL"));
        assertTrue(sqlRefused("DELETE FROM inv.offers"));

        var refusedOne = created("inv/offers", offer("Half price", "PercentOff", "50", ",'days':['Monday'],'from':'17:00:00'"));
        assertEquals("17:00:00", refusedOne.text("from"));
        assertNull(refusedOne.text("to"));
        assertEquals("Rejected", expect(200, "checker", "POST", "inv/offers/" + refusedOne.text("id") + "/reject", "{'remarks':'too much'}").text("state"));
        assertEquals(2, get("inv/offers").body().size());
    }
}
