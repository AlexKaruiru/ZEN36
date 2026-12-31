package com.zen36.sales;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.Receivables.CreateInvoiceCommand;
import com.zen36.ledger.contracts.Receivables.Line;
import com.zen36.sales.application.QuoteService;
import com.zen36.sales.domain.CustomerStanding;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET stories for selling on the Java backend, same amounts: prices, quote, order, deliver, invoice, take back, and what is refused. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,sales", "zen36.sales.cost-of-sales-account-code=5100",
    "zen36.sales.overdue-days-allowed=3650" /* the story has fixed dates */})
class SalesApiTests extends ApiTest {

    private static final String LISTS = "sales/price-lists";
    private static final String QUOTES = "sales/quotes";
    private static final String ORDERS = "sales/sales-orders";
    private static final String DELIVERIES = "sales/deliveries";
    private static final String INVOICES = "sales/sales-invoices";
    private static final String RETURNS = "sales/returns";

    private final LocalDate today = BusinessTime.today();

    private static String order(String customer, String day, String warehouse, String... lines) {
        return "{'customerCode':'%s','orderDate':'2026-12-%s','warehouseCode':%s,'lines':[%s]}".formatted(customer, day, warehouse == null ? "null" : "'" + warehouse + "'", String.join(",", lines));
    }

    private static String stockLine(String item, String quantity, String price, String tax, String discount) {
        return "{'itemCode':'%s','incomeAccountCode':'4000','description':'A4 paper','quantity':%s,'unitPrice':%s,'taxCode':%s,'discountPercent':%s}".formatted(item, quantity, price, tax, discount);
    }

    private static String paperLine(String quantity, String price) { return stockLine("PAPER", quantity, price, "null", "0"); }

    private static String serviceLine(String account, String quantity, String price) {
        return "{'incomeAccountCode':'%s','description':'Training day','quantity':%s,'unitPrice':%s}".formatted(account, quantity, price);
    }

    /** "1 30": line 1, 30 of it. */
    private static String lines(String... specs) {
        var lines = new ArrayList<String>();
        for (var spec : specs) {
            var p = spec.split(" ");
            lines.add("{'lineNo':%s,'quantity':%s}".formatted(p[0], p[1]));
        }
        return String.join(",", lines);
    }

    private static String delivery(String orderId, String day, String... lines) { return "{'orderId':'%s','date':'2026-12-%s','lines':[%s]}".formatted(orderId, day, lines(lines)); }

    private static String invoice(String orderId, String day, String... lines) { return "{'orderId':'%s','invoiceDate':'2026-12-%s','lines':[%s]}".formatted(orderId, day, lines(lines)); }

    private static String back(String deliveryId, String invoiceId, String day, String quantity, boolean toStock) {
        return "{'deliveryId':'%s','invoiceId':%s,'date':'2026-12-%s','reason':'Wrong size','lines':[{'lineNo':1,'quantity':%s,'toStock':%s}]}"
            .formatted(deliveryId, invoiceId == null ? "null" : "'" + invoiceId + "'", day, quantity, toStock);
    }

    private String approvedOrder(String json) throws Exception {
        var id = created(ORDERS, json).text("id");
        approve("checker", ORDERS + "/" + id);
        return id;
    }

    private Reply delivered(String orderId, String day, String... lines) throws Exception {
        var delivery = approve("checker", DELIVERIES + "/" + created(DELIVERIES, delivery(orderId, day, lines)).text("id"));
        assertNotNull(delivery.text("postedAt"), delivery.body().toString());
        return delivery;
    }

    /** One field of the order's first line. */
    private String line(String orderId, String field) throws Exception {
        return get(ORDERS + "/" + orderId).body().path("lines").get(0).path(field).decimalValue().stripTrailingZeros().toPlainString();
    }

    @Test
    void selling_from_price_list_to_return() throws Exception {
        tradingSetup();
        var opening = created("inv/stock-documents", "{'kind':'Receipt','date':'2026-12-01','warehouseCode':'MAIN','contraAccountCode':'2100','lines':[{'itemCode':'PAPER','quantity':100,'unitCost':500}]}");
        approve("checker", "inv/stock-documents/" + opening.text("id"));
        assertEquals("100 worth 50000", paper());
        orderChecks();
        sellingAndTakingBack();
        takenBackBeforeTheInvoice();
        priceLists();
        quoteToOrder();
        correctingAndClosing();
        refusedByInventory();
        lostSave();
        twoAtOnce();
        creditAndReservedStock();
        keptByTheDatabase();
    }

    private void orderChecks() throws Exception {
        expect(200, "maker", "PUT", "inv/items/PAPER/selling", "{'taxCode':'V16'}");
        var choices = get("sales/choices").body();
        for (var item : choices.path("items")) {
            if (item.path("code").asString().equals("PAPER")) {
                assertEquals("V16", item.path("taxCode").asString());
            }
        }
        assertEquals(List.of("KES", "KES"), List.of(choices.path("baseCurrencyCode").asString(), choices.path("customers").get(0).path("currencyCode").asString()));
        for (var list : List.of("items", "warehouses", "incomeAccounts", "taxCodes")) {
            assertTrue(choices.path(list).size() > 0, list);
        }
        refused(400, "request.invalid", "maker", "POST", ORDERS, order("C1", "10", "MAIN"));
        refused(404, "sales.customer_not_found", "maker", "POST", ORDERS, order("NOBODY", "10", "MAIN", paperLine("1", "1")));
        refused(400, "sales.warehouse_required", "maker", "POST", ORDERS, order("C1", "10", null, paperLine("1", "1")));
        refused(404, "sales.warehouse_not_found", "maker", "POST", ORDERS, order("C1", "10", "NONE", paperLine("1", "1")));
        refused(404, "sales.item_not_found", "maker", "POST", ORDERS, order("C1", "10", "MAIN", stockLine("GHOST", "1", "1", "null", "0")));
        refused(400, "sales.line_invalid", "maker", "POST", ORDERS, order("C1", "10", "MAIN", paperLine("1.00001", "1")));
        refused(400, "sales.discount_invalid", "maker", "POST", ORDERS, order("C1", "10", "MAIN", stockLine("PAPER", "1", "1", "null", "101")));
        refused(404, "ledger.tax_code_not_found", "maker", "POST", ORDERS, order("C1", "10", "MAIN", stockLine("PAPER", "1", "1", "'NOPE'", "0")));
        refused(422, "sales.account_wrong_type", "maker", "POST", ORDERS, order("C1", "10", null, serviceLine("5200", "1", "1"))); // an expense is not income
        var cancelled = approvedOrder(order("C1", "10", null, serviceLine("4000", "1", "20000")));
        assertEquals("Cancelled", expect(200, "maker", "POST", ORDERS + "/" + cancelled + "/cancel", null).text("state"));
        refused(422, "sales.order_not_open", "maker", "POST", DELIVERIES, delivery(cancelled, "11", "1 1"));
    }

    /** 30 of 100 reams sold at 800 with VAT; 5 come back: 4 good ones, then a wet one that is credited but not put back. */
    private void sellingAndTakingBack() throws Exception {
        var so = created(ORDERS, order("c1", "10", "main", stockLine("paper", "30", "800", "'v16'", "0")));
        var id = so.text("id");
        assertEquals(List.of("24000", "City School", "Open", "Pending"), List.of(so.number("netTotal").toPlainString(), so.text("customerName"), so.text("state"), so.text("status")));
        assertTrue(so.text("number").startsWith("SO-"));
        refused(422, "sales.order_not_open", "maker", "POST", DELIVERIES, delivery(id, "11", "1 1")); // not approved yet
        refused(422, "audit.maker_cannot_check", "maker", "POST", ORDERS + "/" + id + "/approve", null);
        approve("checker", ORDERS + "/" + id);
        refused(422, "sales.over_delivery", "maker", "POST", DELIVERIES, delivery(id, "11", "1 31"));
        refused(422, "sales.over_invoice", "maker", "POST", INVOICES, invoice(id, "11", "1 1")); // nothing delivered
        var dn = delivered(id, "11", "1 30").text("id");
        assertEquals("70 worth 35000", paper());
        balances("5100 15000", "1200 35000");
        var inv = created(INVOICES, invoice(id, "11", "1 30"));
        assertEquals(d("27840"), inv.number("grossTotal"));
        approve("checker", "ledger/ar/invoices/" + inv.text("arInvoiceId"));
        balances("1100 27840", "4000 -24000", "2200 -3840");
        refused(422, "sales.over_invoice", "maker", "POST", INVOICES, invoice(id, "12", "1 1"));
        assertEquals("Closed", get(ORDERS + "/" + id).text("state"));

        var invId = inv.text("id");
        refused(422, "sales.return_needs_invoice", "maker", "POST", RETURNS, back(dn, null, "14", "1", true)); // all of it is invoiced
        refused(422, "sales.over_return", "maker", "POST", RETURNS, back(dn, invId, "14", "31", true));
        refused(400, "sales.return_too_early", "maker", "POST", RETURNS, back(dn, invId, "10", "1", true));
        var path = RETURNS + "/" + created(RETURNS, back(dn, invId, "14", "4", true)).text("id");
        refused(409, "sales.return_open", "maker", "POST", RETURNS, back(dn, invId, "14", "1", true));
        refused(422, "audit.maker_cannot_check", "maker", "POST", path + "/approve", null);
        assertEquals("70 worth 35000", paper());
        var back = approve("checker", path);
        assertTrue(back.text("creditNoteNumber").startsWith("CN-") && back.text("stockDocumentNumber").startsWith("SR-"), back.body().toString());
        assertEquals("74 worth 37000", paper());
        balances("5100 13000", "1200 37000", "1100 27840"); // finance has not approved the credit note yet
        var notePath = "ledger/ar/credit-notes/" + back.text("creditNoteId");
        var note = get(notePath);
        assertEquals(List.of("sales", back.text("number"), "3712"), List.of(note.text("sourceModule"), note.text("reference"), note.number("grossTotal").toPlainString()));
        assertTrue(send("checker", "PUT", notePath, "{'partyCode':'C1','date':'2026-12-14','description':'Other','lines':[{'description':'Other','accountCode':'4000','quantity':1,'unitPrice':1}]}")
            .status() >= 400); // it belongs to the return
        refused(422, "audit.maker_cannot_check", "checker", "POST", notePath + "/approve", null); // approved the return
        approve("finance", notePath);
        balances("1100 24128", "4000 -20800", "2200 -3328");

        var wet = approve("checker", RETURNS + "/" + created(RETURNS, back(dn, invId, "14", "1", false)).text("id"));
        assertNull(wet.text("stockDocumentNumber"));
        approve("finance", "ledger/ar/credit-notes/" + wet.text("creditNoteId"));
        assertEquals("74 worth 37000", paper());
        balances("1100 23200");
        refused(422, "sales.over_return", "maker", "POST", RETURNS, back(dn, invId, "14", "26", true));
    }

    /** 3 of 10 come back before they are invoiced, so 7 are; one of those comes back while its invoice still waits. */
    private void takenBackBeforeTheInvoice() throws Exception {
        var id = approvedOrder(order("C1", "14", "MAIN", paperLine("10", "800")));
        var dn = created(DELIVERIES, delivery(id, "15", "1 10")).text("id");
        refused(409, "sales.delivery_open", "maker", "POST", DELIVERIES, delivery(id, "15", "1 1"));
        refused(422, "sales.not_delivered", "maker", "POST", RETURNS, back(dn, null, "16", "1", true));
        approve("checker", DELIVERIES + "/" + dn);
        var unbilled = approve("checker", RETURNS + "/" + created(RETURNS, back(dn, null, "16", "3", true)).text("id"));
        assertNull(unbilled.text("creditNoteNumber"));
        assertEquals("67 worth 33500", paper());
        var inv = created(INVOICES, invoice(id, "16", "1 7"));
        assertEquals(List.of("Closed", "3"), List.of(get(ORDERS + "/" + id).text("state"), line(id, "returned")));

        var path = RETURNS + "/" + created(RETURNS, back(dn, inv.text("id"), "17", "1", true)).text("id");
        assertTrue(approve("checker", path).text("postingError").contains("INV-")); // finance has not approved the invoice
        assertEquals("67 worth 33500", paper());
        refused(422, "sales.return_posting_failed", "checker", "POST", path + "/post", null);
        approve("checker", "ledger/ar/invoices/" + inv.text("arInvoiceId"));
        assertNull(expect(200, "checker", "POST", path + "/post", null).text("postingError"));
        assertEquals("68 worth 34000", paper());
        assertEquals(2, get(RETURNS + "?orderId=" + id).body().size());
    }

    private static String price(String item, String quantity, String day, String price) {
        return "{'itemCode':'%s','minQuantity':%s,'effectiveFrom':'%s','unitPrice':%s}".formatted(item, quantity, day, price);
    }

    private void priceLists() throws Exception {
        created(LISTS, "{'code':'retail','name':'Retail','currencyCode':'kes','isDefault':true}");
        created(LISTS, "{'code':'TRADE','name':'Trade','currencyCode':'KES','isDefault':true}");
        expect(200, "maker", "PUT", LISTS + "/RETAIL", "{'name':'Retail','isDefault':true,'isActive':true}"); // takes the default back
        assertEquals("1", scalar("SELECT COUNT(*) FROM sales.price_lists WHERE is_default"));
        refused(409, "sales.price_list_exists", "maker", "POST", LISTS, "{'code':'RETAIL','name':'Again','currencyCode':'KES','isDefault':false}");
        refused(400, "sales.price_list_invalid", "maker", "POST", LISTS, "{'code':'NO SPACES','name':'x','currencyCode':'KES','isDefault':false}");
        refused(404, "sales.price_list_not_found", "maker", "GET", LISTS + "/NONE", null);
        refused(404, "sales.item_not_found", "maker", "POST", LISTS + "/RETAIL/prices", "{'prices':[" + price("GHOST", "0", "2026-12-01", "1") + "]}");
        refused(400, "sales.price_invalid", "maker", "POST", LISTS + "/RETAIL/prices", "{'prices':[" + price("PAPER", "0", "2026-12-01", "-1") + "]}");
        var prices = expect(200, "maker", "POST", LISTS + "/RETAIL/prices", "{'prices':[" + String.join(",", price("paper", "0", "2026-12-01", "790"), price("PAPER", "20", "2026-12-01", "760"),
            price("PAPER", "100", "2026-12-01", "1"), price("PAPER", "0", "2027-06-01", "900"), price("PAPER", "0", "2026-12-01", "800")) + "]}").body().path("prices");
        assertEquals(4, prices.size()); // the last one corrected the first
        assertEquals("2027-06-01", prices.get(0).path("effectiveFrom").asString());
        var left = expect(200, "maker", "DELETE", LISTS + "/RETAIL/prices/" + prices.get(3).path("id").asString(), null);
        assertEquals(3, left.body().path("prices").size());

        expect(200, "maker", "PUT", "sales/customer-terms/C1", "{'discountPercent':5}");
        var proposed = get("sales/prices?customerCode=c1&date=2026-12-10");
        assertEquals(List.of("RETAIL", "5", "2", "800"), List.of(proposed.text("priceListCode"), proposed.number("discountPercent").toPlainString(), "" + proposed.body().path("prices").size(),
            proposed.body().path("prices").get(0).path("unitPrice").decimalValue().stripTrailingZeros().toPlainString()));
        // A list of their own prices an item for all its quantities; the default one fills the rest.
        expect(200, "maker", "POST", LISTS + "/TRADE/prices", "{'prices':[" + price("PAPER", "0", "2026-12-01", "700") + "]}");
        assertEquals("TRADE", expect(200, "maker", "PUT", "sales/customer-terms/C1", "{'priceListCode':'trade','discountPercent':5}").text("priceListCode"));
        proposed = get("sales/prices?customerCode=C1&date=2026-12-10");
        assertEquals(List.of("TRADE", "1"), List.of(proposed.text("priceListCode"), "" + proposed.body().path("prices").size()));
        assertEquals("1", get(LISTS).body().get(1).path("customers").asString());
        assertEquals("RETAIL", get("sales/prices?currencyCode=KES&date=2026-12-10").text("priceListCode"));
        expect(200, "maker", "PUT", "sales/customer-terms/C1", "{'discountPercent':0}");
        assertEquals(0, get("sales/customer-terms").body().size());
        expect(200, "maker", "PUT", "sales/customer-terms/C1", "{'discountPercent':5}");
    }

    private String quote(String customer, int days, String discount) {
        return "{%s,'quoteDate':'%s','validUntil':'%s','lines':[%s]}".formatted(customer, today, today.plusDays(days), stockLine("PAPER", "20", "760", "'V16'", discount));
    }

    /** 10% off at the customer's usual price of 722 (760 less 5%); the quote keeps it when the offer is stopped. */
    private void offerOnQuoteAndOrder() throws Exception {
        var offer = "inv/offers/" + created("inv/offers", "{'name':'Paper week','kind':'PercentOff','value':10,'firstDay':'%s','lastDay':'%s','items':['PAPER']}".formatted(today, today.plusDays(7))).text("id");
        approve("checker", offer);
        assertEquals("Paper week", get("sales/prices?customerCode=C1&date=" + today).body().path("offers").get(0).path("name").asString());
        assertEquals(0, get("sales/prices?currencyCode=USD&date=" + today).body().path("offers").size());
        var quoted = created(QUOTES, quote("'withOffers':true,'customerCode':'C1'", 2, "5"));
        assertEquals("649.8 OFF-000001", priced(quoted));
        assertNull(created(QUOTES, quote("'withOffers':true,'customerCode':'C1'", 2, "6")).body().path("lines").get(0).path("offerCode").asString(null)); // a price of its own
        approve("checker", QUOTES + "/" + quoted.text("id"));
        expect(200, "maker", "POST", offer + "/stop", null);

        var order = "{'withOffers':true,'customerCode':'C1','orderDate':'%s','warehouseCode':'MAIN','quoteId':'%s','lines':[%s,%s]}".formatted(today, quoted.text("id"),
            stockLine("PAPER", "20", "760", "'V16'", "5"), stockLine("PAPER", "21", "760", "'V16'", "5"));
        var so = created(ORDERS, order);
        assertEquals("649.8 OFF-000001", priced(so));
        assertEquals("722", so.body().path("lines").get(1).path("unitPrice").decimalValue().stripTrailingZeros().toPlainString()); // not the quantity that was quoted
        assertEquals("649.8 OFF-000001", priced(expect(200, "maker", "PUT", ORDERS + "/" + so.text("id"), order)));
        assertTrue(sqlRefused("UPDATE sales.sales_order_lines SET offer_code = NULL, offer_name = NULL WHERE offer_code IS NOT NULL"));
        expect(200, "checker", "POST", ORDERS + "/" + so.text("id") + "/reject", "{'remarks':'Only tried'}");
    }

    private static String priced(Reply r) {
        var line = r.body().path("lines").get(0);
        return line.path("unitPrice").decimalValue().stripTrailingZeros().toPlainString() + " " + line.path("offerCode").asString();
    }

    private void quoteToOrder() throws Exception {
        refused(400, "sales.quote_needs_name", "maker", "POST", QUOTES, quote("'currencyCode':'KES'", 7, "0"));
        refused(400, "sales.valid_until_invalid", "maker", "POST", QUOTES, quote("'customerCode':'C1'", -1, "0"));
        var made = created(QUOTES, quote("'customerCode':'C1'", 2, "50"));
        var path = QUOTES + "/" + made.text("id");
        var corrected = expect(200, "maker", "PUT", path, quote("'customerCode':'C1'", 2, "10"));
        assertEquals(List.of("13680", "2188.8", made.text("number")), List.of(corrected.number("netTotal").toPlainString(), corrected.number("taxTotal").toPlainString(), corrected.text("number")));
        assertEquals("722", corrected.body().path("lines").get(0).path("agreedPrice").decimalValue().stripTrailingZeros().toPlainString()); // 760 less 5%
        refused(422, "sales.quote_not_open", "maker", "POST", path + "/decline", "{'reason':'Too early'}");
        approve("checker", path);
        assertTrue(sqlRefused("UPDATE sales.sales_quotes SET net_total = 1") && sqlRefused("DELETE FROM sales.sales_quote_lines"));
        assertEquals(List.of(made.text("number") + " maker"), context.getBean(QuoteService.class).due(today).stream().map(r -> r.number() + " " + r.user()).toList());

        var order = "{'customerCode':'C1','orderDate':'%s','warehouseCode':'MAIN','quoteId':'%s','lines':[%s]}".formatted(today, made.text("id"), stockLine("PAPER", "20", "760", "'V16'", "10"));
        var so = created(ORDERS, order);
        assertEquals("684", line(so.text("id"), "unitPrice"));
        assertEquals(List.of("Ordered", so.text("number")), List.of(get(path).text("outcome"), get(path).text("orderNumber")));
        refused(422, "sales.quote_not_open", "maker", "POST", ORDERS, order); // once
        assertTrue(sqlRefused("UPDATE sales.sales_order_lines SET discount_percent = 0 WHERE discount_percent = 10"));
        expect(200, "checker", "POST", ORDERS + "/" + so.text("id") + "/reject", "{'remarks':'Too low'}");
        assertEquals("Open", get(path).text("outcome"));
        expect(200, "maker", "POST", path + "/extend", "{'validUntil':'%s'}".formatted(today.plusDays(30)));
        assertEquals(List.of(), context.getBean(QuoteService.class).due(today));
        assertEquals("Declined", expect(200, "maker", "POST", path + "/decline", "{'reason':'Bought elsewhere'}").text("outcome"));
        assertEquals(1, get(QUOTES + "?outcome=Declined").body().size());

        offerOnQuoteAndOrder();

        // Somebody who is not a customer yet; the order goes to the customer made since.
        var visitor = created(QUOTES, quote("'customerName':'New Hope Academy','currencyCode':'kes'", 7, "0"));
        assertNull(visitor.text("customerCode"));
        approve("checker", QUOTES + "/" + visitor.text("id"));
        created(ORDERS, order.replace(made.text("id"), visitor.text("id")));
    }

    private void correctingAndClosing() throws Exception {
        var so = created(ORDERS, order("C1", "17", "MAIN", paperLine("10", "800"), paperLine("5", "800")));
        var path = ORDERS + "/" + so.text("id");
        var fixed = expect(200, "maker", "PUT", path, order("C1", "18", "MAIN", paperLine("4", "810")));
        assertEquals(List.of(so.text("number"), "3240", "1", "Pending"), List.of(fixed.text("number"), fixed.number("netTotal").toPlainString(), "" + fixed.body().path("lines").size(), fixed.text("status")));
        assertEquals("audit.changed_since_seen", expect(409, "checker", "POST", path + "/approve", "{'changedAt':'" + so.text("changedAt") + "'}").code());
        approve("checker", path);
        delivered(so.text("id"), "19", "1 1");
        refused(422, "sales.order_has_deliveries", "maker", "POST", path + "/cancel", null);
        assertEquals("Closed", expect(200, "maker", "POST", path + "/close", null).text("state"));
        refused(422, "sales.order_not_open", "maker", "POST", DELIVERIES, delivery(so.text("id"), "19", "1 1"));
        created(INVOICES, invoice(so.text("id"), "19", "1 1")); // what went out is still invoiced
        assertEquals("67 worth 33500", paper());
    }

    /** More than there is: the reason is kept, nothing moved, and posting again works once there is enough. */
    private void refusedByInventory() throws Exception {
        var id = approvedOrder(order("C1", "20", "MAIN", paperLine("70", "800")));
        var waiting = DELIVERIES + "/" + created(DELIVERIES, delivery(id, "20", "1 70")).text("id");
        var refused = approve("checker", waiting);
        assertEquals("Approved", refused.text("status"));
        assertNull(refused.text("postedAt"));
        assertNotNull(refused.text("postingError"));
        assertEquals(List.of("0", "67 worth 33500"), List.of(line(id, "delivered"), paper()));
        refused(422, "sales.posting_failed", "checker", "POST", waiting + "/post", null);
        refused(409, "sales.delivery_open", "maker", "POST", DELIVERIES, delivery(id, "20", "1 1"));
        var more = created("inv/stock-documents", "{'kind':'Receipt','date':'2026-12-20','warehouseCode':'MAIN','contraAccountCode':'2100','lines':[{'itemCode':'PAPER','quantity':33,'unitCost':500}]}");
        approve("checker", "inv/stock-documents/" + more.text("id"));
        assertNull(expect(200, "checker", "POST", waiting + "/post", null).text("postingError"));
        assertEquals(List.of("70", "30 worth 15000"), List.of(line(id, "delivered"), paper()));
        refused(409, "sales.not_postable", "checker", "POST", waiting + "/post", null);
    }

    /** An invoice that receivables has but our lost save does not is taken over. */
    private void lostSave() throws Exception {
        var id = approvedOrder(order("C1", "20", null, serviceLine("4000", "2", "50")));
        assertNull(delivered(id, "20", "1 2").text("stockDocumentNumber")); // no stock moved
        var next = "SIV-%06d".formatted(Integer.parseInt(scalar("SELECT last_number FROM sales.document_counters WHERE series = 'SIV'")) + 1);
        CurrentUser.runAs("maker", () -> context.getBean(OwnTransaction.class).run(() -> context.getBean(Receivables.class).createInvoice(new CreateInvoiceCommand("C1", LocalDate.of(2026, 12, 20), next,
            "Left behind", List.of(new Line("Training day", "4000", BigDecimal.ONE, new BigDecimal(50), null)), "sales"))));
        var linked = created(INVOICES, invoice(id, "20", "1 1"));
        assertEquals(next, linked.text("number"));
        assertEquals(linked.text("arInvoiceNumber"), scalar("SELECT number FROM ledger.ar_invoices WHERE reference = '" + next + "'"));
        assertEquals("1", scalar("SELECT COUNT(*) FROM ledger.ar_invoices WHERE reference = '" + next + "'"));
    }

    /** The same delivery invoiced by four people at the same moment: one invoice, not four. */
    private void twoAtOnce() throws Exception {
        var id = approvedOrder(order("C1", "20", null, serviceLine("4000", "10", "10")));
        delivered(id, "20", "1 10");
        try (var threads = Executors.newFixedThreadPool(4)) {
            var tasks = new ArrayList<Callable<Integer>>();
            for (var i = 0; i < 4; i++) {
                tasks.add(() -> send("maker", "POST", INVOICES, invoice(id, "20", "1 10")).status());
            }
            var answers = new ArrayList<Integer>();
            for (var f : threads.invokeAll(tasks)) {
                answers.add(f.get());
            }
            assertEquals(List.of(201, 422, 422, 422), answers.stream().sorted().toList());
        }
        assertEquals(1, get(INVOICES + "?orderId=" + id).body().size());
    }

    /** Who is approved first gets the stock; over the credit limit someone has to allow it, and what went out is billed all the same. */
    private void creditAndReservedStock() throws Exception {
        created("ledger/ar/customers", "{'code':'C9','name':'Late Payer','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':0,'creditLimit':3000}");
        var owed = created("ledger/ar/invoices", "{'customerCode':'C9','invoiceDate':'2026-12-01','description':'Old debt','lines':[{'description':'Work','incomeAccountCode':'4000','quantity':1,'unitPrice':500}]}");
        approve("checker", "ledger/ar/invoices/" + owed.text("id"));

        assertEquals("30 worth 15000", paper());
        var first = approvedOrder(order("C9", "21", "MAIN", paperLine("28", "1")));
        var second = approvedOrder(order("C9", "21", "MAIN", paperLine("5", "1")));
        var stock = get(ORDERS + "/" + second + "/checks").body().path("stock").get(0);
        assertEquals(List.of("5", "30", "28", "2", "3"), List.of("needed", "onHand", "reserved", "free", "missing").stream().map(f -> stock.path(f).decimalValue().stripTrailingZeros().toPlainString()).toList());
        assertEquals("33", get("inv/balances?itemCode=PAPER").body().get(0).path("reserved").decimalValue().stripTrailingZeros().toPlainString());
        var waiting = DELIVERIES + "/" + created(DELIVERIES, delivery(second, "21", "1 5")).text("id");
        assertEquals("PAPER: 30 in stock, but 28 is reserved for orders approved earlier.", approve("checker", waiting).text("postingError"));
        expect(200, "maker", "POST", ORDERS + "/" + first + "/close", null);
        assertNotNull(expect(200, "checker", "POST", waiting + "/post", null).text("postedAt"));

        var big = created(ORDERS, order("C9", "22", null, serviceLine("4000", "1", "3000"))).text("id");
        var credit = get(ORDERS + "/" + big + "/checks").body().path("credit");
        assertEquals(List.of("3000", "500", "5", "3000", "3505", "500"), List.of("limit", "owes", "otherOrders", "thisOrder", "wouldOwe", "overdue").stream()
            .map(f -> credit.path(f).decimalValue().stripTrailingZeros().toPlainString()).toList());
        assertEquals(LocalDate.of(2026, 12, 1).until(today, java.time.temporal.ChronoUnit.DAYS), credit.path("daysLate").asLong());
        assertTrue(credit.path("overLimit").asBoolean() && !credit.path("tooLate").asBoolean());
        var approve = ORDERS + "/" + big + "/approve";
        refused(422, "sales.credit_stopped", "checker", "POST", approve, null);
        refused(400, "sales.credit_reason_required", "checker", "POST", approve, "{'allowOverCredit':true}");
        assertEquals("Would owe 3,505.00, at most 3,000.00 is allowed.",
            expect(200, "checker", "POST", approve, "{'allowOverCredit':true,'remarks':'Pays on Friday'}").text("creditException"));
        assertTrue(sqlRefused("UPDATE sales.sales_orders SET credit_exception = NULL WHERE credit_exception IS NOT NULL"));
        delivered(big, "22", "1 1");
        created(INVOICES, invoice(big, "22", "1 1")); // over the limit, but it went out
        var late = new CustomerStanding(null, BigDecimal.TEN, BigDecimal.ZERO, BigDecimal.ONE, BigDecimal.TEN, 31, 30);
        assertEquals("The oldest unpaid invoice is 31 days late, 10.00 in all.", late.reason());
        assertTrue(late.tooLate() && !late.overLimit() && !late.isGood());
    }

    private void keptByTheDatabase() throws Exception {
        for (var sql : List.of("UPDATE sales.sales_returns SET reason = 'x'", "UPDATE sales.sales_return_lines SET quantity = 1", "DELETE FROM sales.sales_returns",
            "UPDATE sales.sales_order_lines SET returned = 0 WHERE returned > 0", "UPDATE sales.sales_orders SET customer_code = 'C2'", "UPDATE sales.delivery_lines SET quantity = 1",
            "DELETE FROM sales.sales_invoices", "UPDATE sales.sales_quotes SET outcome = 'Open', decline_reason = NULL")) {
            assertTrue(sqlRefused(sql), sql);
        }
        // Stock is worth what its ledger account says.
        assertEquals(balance("1200"), d(scalar("SELECT SUM(value) FROM inv.stock_balances")));
        var settings = get("iam/settings").body().path("settings").toString();
        for (var key : List.of("Sales:CostOfSalesAccountCode", "Approvals:Modules:sales:Records:quote", "Approvals:Modules:sales:Records:sales_order", "Approvals:Modules:sales:Records:delivery",
            "Approvals:Modules:sales:Records:return")) {
            assertTrue(settings.contains(key), key);
        }
        assertTrue(context.getBean(ApprovalPolicy.class).isRequired("sales.return"));
    }
}
