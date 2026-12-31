package com.zen36.pos;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of a basket set aside at one till and taken back at another, once. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,inv,pos")
class HeldSaleApiTests extends ApiTest {

    private static String basket(String reference, String note, String quantity) {
        return ("{'clientReference':'%s','note':%s,'lines':[{'itemCode':'soda','pack':null,'quantity':%s,'unitPrice':60,'taxCode':'V16','priceChanged':false},"
            + "{'itemCode':'SODA','pack':'Crate','quantity':1,'unitPrice':1300,'taxCode':null,'priceChanged':true}]}").formatted(reference, note == null ? "null" : "'" + note + "'", quantity);
    }

    @Test
    void aBasketIsHeldAtOneTillAndRecalledOnceAtAnother() throws Exception {
        created("ledger/accounts", "{'code':'1010','name':'Cash','type':'Asset'}");
        created("inv/warehouses", "{'code':'SHOP','name':'Shop'}");
        created("inv/warehouses", "{'code':'ANNEX','name':'Annex'}");
        var shifts = new ArrayList<String>();
        for (var t : List.of("T1 SHOP", "T2 SHOP", "T3 ANNEX")) {
            var p = t.split(" ");
            created("pos/tills", "{'code':'%s','name':'%s','warehouseCode':'%s','cashAccountCode':'1010'}".formatted(p[0], p[0], p[1]));
            shifts.add("pos/shifts/" + created("pos/shifts", "{'tillCode':'%s','cashier':'maker','openingFloat':0}".formatted(p[0])).text("id"));
        }
        var one = shifts.get(0);
        var two = shifts.get(1);
        var annex = shifts.get(2);
        refused(400, "pos.held_sale_empty", "maker", "POST", one + "/held", "{'clientReference':'x','lines':[]}");
        refused(400, "pos.amount_invalid", "maker", "POST", one + "/held", basket("x", null, "0"));
        refused(404, "pos.shift_not_found", "maker", "POST", "pos/shifts/" + UUID.randomUUID() + "/held", basket("x", null, "2"));

        var held = expect(200, "maker", "POST", one + "/held", basket("a", " Red jacket ", "2"));
        var id = held.text("id");
        assertEquals("T1 Red jacket Held maker", String.join(" ", held.text("tillCode"), held.text("note"), held.text("status"), held.text("heldBy")));
        assertEquals(id, expect(200, "maker", "POST", one + "/held", basket("a", "Again", "2")).text("id")); // the answer got lost: not held twice
        var other = expect(200, "maker", "POST", one + "/held", basket("b", null, "2")).text("id");

        var list = get(two + "/held").body();
        assertEquals(List.of(id, other), List.of(list.get(0).path("id").stringValue(), list.get(1).path("id").stringValue()));
        assertEquals(0, get(annex + "/held").body().size()); // sells other stock
        refused(404, "pos.held_sale_not_found", "maker", "POST", annex + "/held/" + id + "/recall", null);

        var recalled = expect(200, "maker", "POST", two + "/held/" + id + "/recall", null);
        var crate = recalled.body().path("lines").get(1);
        assertEquals("Recalled SODA Crate true", String.join(" ", recalled.text("status"), crate.path("itemCode").stringValue(), crate.path("pack").stringValue(),
            crate.path("priceChanged").booleanValue() + ""));
        assertEquals(0, crate.path("unitPrice").decimalValue().compareTo(d("1300")));
        expect(200, "maker", "POST", two + "/held/" + id + "/recall", null); // the same till may ask again
        refused(409, "pos.held_sale_gone", "maker", "POST", one + "/held/" + id + "/recall", null);
        refused(409, "pos.held_sale_gone", "maker", "POST", one + "/held/" + id + "/discard", null);

        // Both tills reach for the last one at the same moment.
        try (var threads = Executors.newFixedThreadPool(2)) {
            var answers = new ArrayList<Integer>();
            var calls = List.of(one, two).stream().map(s -> (Callable<Integer>) () -> send("maker", "POST", s + "/held/" + other + "/recall", null).status()).toList();
            for (var f : threads.invokeAll(calls)) {
                answers.add(f.get());
            }
            assertEquals(List.of(200, 409), answers.stream().sorted().toList());
        }
        assertEquals(0, get(one + "/held").body().size());

        // Discarded ones stay on record, and nothing of it counts as sold.
        var third = expect(200, "maker", "POST", one + "/held", basket("c", null, "2")).text("id");
        assertEquals("Discarded", expect(200, "maker", "POST", one + "/held/" + third + "/discard", null).text("status"));
        assertEquals(0, get(one).body().path("salesCount").intValue());
        // Selling ends on till 1: the next cashier opens it at once and takes over what was held, the drawer is counted later.
        var left = expect(200, "maker", "POST", one + "/held", basket("d", null, "2")).text("id");
        var ended = expect(200, "maker", "POST", one + "/end-selling", null);
        assertEquals("Counting", ended.text("status"));
        expect(200, "maker", "POST", one + "/end-selling", null);
        refused(422, "pos.shift_closed", "maker", "POST", one + "/held", basket("e", null, "2"));
        refused(422, "pos.shift_not_closed", "maker", "POST", one + "/post", null);
        var next = created("pos/shifts", "{'tillCode':'T1','cashier':'maker','openingFloat':0}").text("id");
        var open = get("pos/shifts?tillCode=T1&openOnly=true").body();
        assertEquals("1 " + next, open.size() + " " + open.get(0).path("id").stringValue());
        expect(200, "maker", "POST", "pos/shifts/" + next + "/held/" + left + "/recall", null);
        assertEquals("Closed", expect(200, "maker", "POST", one + "/close", "{'countedCash':0}").text("status"));
        assertEquals("t", scalar("SELECT (ended_at < closed_at)::text::char(1) FROM pos.shifts WHERE id = '" + one.substring("pos/shifts/".length()) + "'"));
        refused(422, "pos.shift_closed", "maker", "POST", one + "/end-selling", null);
        expect(200, "maker", "POST", "pos/shifts/" + next + "/end-selling", null);
        assertEquals("maker", scalar("SELECT ended_by FROM pos.held_sales WHERE id = '" + third + "'"));
        for (var sql : List.of("DELETE FROM pos.held_sales", "UPDATE pos.held_sale_lines SET quantity = 1", "UPDATE pos.held_sales SET note = 'x' WHERE id = '" + third + "'",
            "UPDATE pos.shifts SET status = 'Open' WHERE id = '" + next + "'", "UPDATE pos.shifts SET ended_at = now() WHERE id = '" + next + "'")) {
            assertTrue(sqlRefused(sql), sql);
        }
    }
}
