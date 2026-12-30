package com.zen36.inventory;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.pos.application.PosDtos.CreateSaleRequest;
import com.zen36.pos.application.PosDtos.SaleLineRequest;
import com.zen36.pos.application.PosDtos.SalePaymentRequest;
import com.zen36.pos.application.ShiftService;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.util.List;
import java.util.Set;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The same story as ItemSellingApiTests of .NET, and a cashier who may not change a price. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,inv,pos")
class ItemSellingApiTests extends ApiTest {

    private static final String SELLING = "inv/items/soda/selling";
    private static final String PACKS = "'packs':[{'name':'Crate','quantity':24,'price':1300,'barcodes':['6161124']},{'name':'Six','quantity':6}]";
    private static final String FULL = "{'groupCode':'DRINKS','price':58,'taxCode':'V16','barcodes':['6161100']," + PACKS + "}";

    private static String item(String code, String more) {
        return "{'code':'%s','name':'%s','unit':'btl','inventoryAccountCode':'1200','adjustmentAccountCode':'5900'%s}".formatted(code, code, more);
    }

    @Test
    void anItemGetsItsGroupPriceBarcodesAndPacksAndTheTillSellsACrate() throws Exception {
        tradingSetup();
        accounts("1010 Asset", "3000 Equity");
        created("inv/warehouses", "{'code':'SHOP','name':'Shop'}");
        created("inv/item-groups", "{'code':'drinks','name':'Drinks'}");
        refused(409, "inv.group_exists", "maker", "POST", "inv/item-groups", "{'code':'DRINKS','name':'Again'}");
        refused(404, "inv.group_not_found", "maker", "POST", "inv/items", item("SODA", ",'groupCode':'FOOD'"));
        refused(422, "inv.tax_code_unusable", "maker", "POST", "inv/items", item("SODA", ",'taxCode':'V8'"));
        assertEquals("V16", get("inv/tax-codes").body().get(0).path("code").asText());
        var soda = created("inv/items", item("SODA", ",'groupCode':'drinks','price':58,'taxCode':'v16','barcode':'6161100'"));
        assertEquals("DRINKS V16", soda.text("groupCode") + " " + soda.text("taxCode"));

        refused(409, "inv.barcode_taken", "maker", "POST", "inv/items", item("WATER", ",'barcode':'6161100'"));
        created("inv/items", item("WATER", ""));
        refused(409, "inv.barcode_taken", "maker", "PUT", SELLING, "{'barcodes':['water']}");
        refused(409, "inv.barcode_taken", "maker", "POST", "inv/items", item("6161100", ""));
        refused(400, "inv.price_invalid", "maker", "PUT", SELLING, "{'price':58.005}");
        refused(400, "inv.pack_invalid", "maker", "PUT", SELLING, "{'packs':[{'name':'BTL','quantity':2}]}");
        refused(400, "inv.pack_invalid", "maker", "PUT", SELLING, "{'packs':[{'name':'Box'}]}");
        refused(400, "inv.barcode_invalid", "maker", "PUT", SELLING, "{'barcodes':['1','1']}");

        expect(200, "maker", "PUT", SELLING, FULL);
        // Again with the crate's barcode on the bottle and another size: the same rows, changed.
        expect(200, "maker", "PUT", SELLING, "{'groupCode':'DRINKS','price':58,'taxCode':'V16','barcodes':['6161124'],'packs':[{'name':'Crate','quantity':12}]}");
        expect(200, "maker", "PUT", SELLING, FULL);
        assertEquals("Crate 24,Six 6", scalar("SELECT string_agg(name || ' ' || trim_scale(quantity), ',' ORDER BY name) FROM inv.item_packs"));
        assertEquals("6161100 -,6161124 Crate", scalar("SELECT string_agg(code || ' ' || coalesce(pack, '-'), ',' ORDER BY code) FROM inv.item_barcodes"));

        expect(200, "maker", "PUT", "inv/item-groups/drinks", "{'name':'Cold drinks','isActive':false}");
        expect(200, "maker", "PUT", SELLING, FULL);
        refused(404, "inv.group_not_found", "maker", "PUT", "inv/items/WATER/selling", "{'groupCode':'DRINKS'}");
        assertTrue(sqlRefused("DELETE FROM inv.item_groups"));
        assertTrue(sqlRefused("UPDATE inv.item_groups SET code = 'X'"));

        var stock = created("inv/stock-documents", "{'kind':'Receipt','date':'2026-12-01','warehouseCode':'SHOP','contraAccountCode':'3000','reference':'OPEN','lines':[{'itemCode':'SODA','quantity':100,'unitCost':30}]}");
        approve("checker", "inv/stock-documents/" + stock.text("id"));
        created("pos/payment-methods", "{'code':'CASH','name':'Cash','kind':'Cash'}");
        created("pos/tills", "{'code':'T1','name':'Front','warehouseCode':'SHOP','cashAccountCode':'1010'}");
        var shift = created("pos/shifts", "{'tillCode':'T1','cashier':'maker','openingFloat':0}").text("id");
        created("pos/sales", ("{'shiftId':'%s','clientReference':'a','payments':[{'methodCode':'CASH','amount':2648}],'lines':["
            + "{'itemCode':'SODA','description':'Soda, crate','quantity':2,'unitPrice':1300,'taxCode':'V16','pack':'crate'},"
            + "{'itemCode':'SODA','description':'Soda','quantity':1,'unitPrice':48,'taxCode':'V16'}]}").formatted(shift));
        assertEquals("24 -,1 58", scalar("SELECT string_agg(trim_scale(pack_size) || ' ' || coalesce(trim_scale(list_price)::text, '-'), ',' ORDER BY line_no) FROM pos.sale_lines"));
        var catalog = get("pos/tills/T1/catalog").toString();
        priceIsFixedForACashier(UUID.fromString(shift));
        assertEquals("51", scalar("SELECT 100 - trim_scale(SUM(quantity * pack_size)) FROM pos.sale_lines"), catalog);
    }

    private void priceIsFixedForACashier(UUID shift) {
        var shifts = context.getBean(ShiftService.class);
        var before = CurrentUser.get();
        CurrentUser.set(new CurrentUser.Caller("maker", Set.of("pos.view", "pos.sales.create"), "test", null));
        try {
            for (var line : List.of(line("50", "V16", null), line("58", null, null), line("1200", "V16", "Crate"))) {
                var refusal = assertThrows(DomainException.class, () -> shifts.sell(sale(shift, line)));
                assertEquals("pos.price_fixed", refusal.error().code());
            }
            var unknown = assertThrows(DomainException.class, () -> shifts.sell(sale(shift, line("58", "V16", "Box"))));
            assertEquals("pos.pack_not_found", unknown.error().code());
        } finally {
            CurrentUser.set(before);
        }
    }

    private static SaleLineRequest line(String price, String tax, String pack) { return new SaleLineRequest("SODA", "Soda", BigDecimal.ONE, new BigDecimal(price), tax, pack); }

    private static CreateSaleRequest sale(UUID shift, SaleLineRequest line) {
        return new CreateSaleRequest(shift, "b", null, null, List.of(line), List.of(new SalePaymentRequest("CASH", new BigDecimal("2000"), null)));
    }
}
