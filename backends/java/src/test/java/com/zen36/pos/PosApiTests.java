package com.zen36.pos;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.contracts.TaxRegister;
import com.zen36.pos.application.PosDtos.OpenShiftRequest;
import com.zen36.pos.application.ShiftService;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;
import java.util.UUID;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET till story on the Java backend, same amounts, and what .NET's own test leaves out: two tills at once, own shifts only, a refused posting. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,pos", "zen36.pos.revenue-account-code=4500", "zen36.pos.cost-of-sales-account-code=5100",
    "zen36.pos.cash-over-short-account-code=5800"})
class PosApiTests extends ApiTest {

    private static final String METHODS = "pos/payment-methods";
    private static final String TILLS = "pos/tills";
    private static final String SHIFTS = "pos/shifts";
    private static final String SALES = "pos/sales";

    private static String sale(String shift, String reference, String quantity, String method, String paid) {
        return ("{'shiftId':'%s','clientReference':'%s','lines':[{'itemCode':'SODA','description':'Soda 500ml','quantity':%s,'unitPrice':116,'taxCode':'V16'}],"
            + "'payments':[{'methodCode':'%s','amount':%s}]}").formatted(shift, reference, quantity, method, paid);
    }

    private static String till(String code, String warehouse, String account) {
        return "{'code':'%s','name':'Till %s','warehouseCode':'%s','cashAccountCode':'%s'}".formatted(code, code, warehouse, account);
    }

    private static String method(String code, String kind, String account) {
        return "{'code':'%s','name':'%s','kind':'%s','accountCode':%s}".formatted(code, code, kind, account == null ? "null" : "'" + account + "'");
    }

    private static String shift(String till, String cashier, String openingFloat) {
        return "{'tillCode':'%s','cashier':'%s','openingFloat':%s}".formatted(till, cashier, openingFloat);
    }

    private static String count(String cash) { return "{'countedCash':%s,'note':'Counted twice'}".formatted(cash); }

    @Test
    void tillsSellCashUpAndPost() throws Exception {
        tradingSetup();
        accounts("1010 Asset", "1030 Asset", "3000 Equity", "4500 Income", "5800 Expense");
        created("inv/warehouses", "{'code':'SHOP','name':'Shop floor'}");
        created("inv/items", "{'code':'SODA','name':'Soda 500ml','unit':'btl','inventoryAccountCode':'1200','adjustmentAccountCode':'5900'}");
        var stock = created("inv/stock-documents", "{'kind':'Receipt','date':'2026-12-01','warehouseCode':'SHOP','contraAccountCode':'3000','reference':'OPEN','lines':[{'itemCode':'SODA','quantity':10,'unitCost':60}]}");
        approve("checker", "inv/stock-documents/" + stock.text("id"));

        setUpChecks();
        sellAndCashUp();
        ownShiftsOnly();
        refusedThenPosted();
        twoAtOnce();
        keptByTheDatabase();
    }

    private void setUpChecks() throws Exception {
        created(METHODS, method("CASH", "Cash", null));
        assertEquals("1030", created(METHODS, method("mpesa", "Mobile", "1030")).text("accountCode"));
        refused(409, "pos.method_exists", "maker", "POST", METHODS, method("CASH", "Cash", null));
        refused(400, "pos.cash_account_rule", "maker", "POST", METHODS, method("CARD", "Card", null));
        refused(422, "pos.account_invalid", "maker", "POST", METHODS, method("CARD", "Card", "4500"));
        refused(404, "pos.warehouse_not_found", "maker", "POST", TILLS, till("T1", "NOWHERE", "1010"));
        refused(400, "pos.text_invalid", "maker", "POST", TILLS, till("T 1", "SHOP", "1010"));
        created(TILLS, till("t1", "SHOP", "1010"));
        refused(409, "pos.till_exists", "maker", "POST", TILLS, till("T1", "SHOP", "1010"));
        expect(200, "maker", "POST", TILLS + "/T1/active", "{'isActive':false}");
        refused(404, "pos.till_not_found", "maker", "POST", SHIFTS, shift("T1", "cashier.one", "0"));
        expect(200, "maker", "POST", TILLS + "/T1/active", "{'isActive':true}");
        refused(404, "pos.till_not_found", "maker", "GET", TILLS + "/T9/catalog", null);
    }

    private void sellAndCashUp() throws Exception {
        var id = created(SHIFTS, shift("T1", "cashier.one", "1000")).text("id");
        refused(409, "pos.shift_open_on_till", "maker", "POST", SHIFTS, shift("T1", "cashier.two", "0"));
        assertEquals(id, get(TILLS).body().get(0).path("openShiftId").stringValue());

        var first = created(SALES, sale(id, "T1-0001", "2", "CASH", "300"));
        assertEquals(List.of("232", "68"), List.of(first.number("total").stripTrailingZeros().toPlainString(), first.number("change").stripTrailingZeros().toPlainString()));
        var line = first.body().path("lines").get(0);
        assertEquals(0, line.path("net").decimalValue().compareTo(d("200")) + line.path("tax").decimalValue().compareTo(d("32")));
        // An offline till sends it again: the same sale, not a second one.
        assertEquals(first.text("id"), expect(200, "maker", "POST", SALES, sale(id, "T1-0001", "2", "CASH", "300")).text("id"));
        refused(422, "pos.underpaid", "maker", "POST", SALES, sale(id, "T1-0002", "1", "MPESA", "100"));
        refused(422, "pos.change_without_cash", "maker", "POST", SALES, sale(id, "T1-0002", "1", "MPESA", "200"));
        refused(404, "pos.items_not_found", "maker", "POST", SALES, sale(id, "T1-0002", "1", "MPESA", "116").replace("SODA", "JUICE"));
        refused(404, "pos.method_not_found", "maker", "POST", SALES, sale(id, "T1-0002", "1", "VISA", "116"));
        refused(422, "pos.sale_time_invalid", "maker", "POST", SALES,
            sale(id, "T1-0002", "1", "MPESA", "116").replace("'lines'", "'soldAt':'" + OffsetDateTime.now(ZoneOffset.UTC).minusDays(1) + "','lines'"));

        var second = created(SALES, sale(id, "T1-0002", "1", "MPESA", "116")).text("id");
        assertEquals("Voided", expect(200, "maker", "POST", SALES + "/" + second + "/void", "{'reason':'Wrong item'}").text("status"));
        refused(422, "pos.sale_voided", "maker", "POST", SALES + "/" + second + "/void", "{'reason':'Wrong item'}");
        created(SALES, sale(id, "T1-0003", "1", "MPESA", "116"));

        var catalog = get(TILLS + "/T1/catalog").body();
        assertEquals("7 at 116 V16", soda(catalog)); // 10 less 3 sold; the voided one is not counted
        assertEquals("V16", catalog.path("taxCodes").get(0).path("code").stringValue());
        // The cashier is not told what should be in the drawer; someone who sees every shift is.
        as("cashier.one", () -> {
            var own = context.getBean(ShiftService.class).get(UUID.fromString(id));
            assertTrue(own.grossSales() == null && own.cashTaken() == null && own.taxTotal() == null && own.payments().isEmpty() && own.salesCount() == 2);
            assertTrue(context.getBean(ShiftService.class).list("T1", true).getFirst().cashTaken() == null);
        });
        assertEquals(0, get(SHIFTS + "/" + id).number("cashTaken").compareTo(d("232")));
        refused(422, "pos.shift_not_closed", "maker", "POST", SHIFTS + "/" + id + "/post", null);

        var closed = expect(200, "maker", "POST", SHIFTS + "/" + id + "/close", count("1230"));
        var b = closed.body();
        assertEquals("2 1 true", b.path("salesCount").intValue() + " " + b.path("voidedCount").intValue() + " " + b.path("posted").booleanValue(), b.toString());
        for (var expected : List.of("grossSales 348", "taxTotal 48", "cashTaken 232", "expectedCash 1232", "variance -2")) {
            var p = expected.split(" ");
            assertEquals(0, closed.number(p[0]).compareTo(d(p[1])), expected);
        }
        // Both receipts, not the voided one, are in the tax register that the VAT return and eTIMS read.
        var receipts = context.getBean(TaxRegister.class).taxDocuments(BusinessTime.today().minusDays(1), BusinessTime.today()).stream().filter(t -> t.number().startsWith("RCPT-")).toList();
        assertEquals(2, receipts.size());
        assertEquals(0, d("48").compareTo(receipts.stream().flatMap(t -> t.lines().stream()).map(TaxRegister.TaxLine::tax).reduce(BigDecimal.ZERO, BigDecimal::add)));
        assertEquals("KES 16", receipts.getFirst().currencyCode() + " " + receipts.getFirst().lines().getFirst().taxRate().stripTrailingZeros().toPlainString());
        balances("4500 -300", "2200 -48", "1030 116", "1010 230", "5800 2", "1200 420", "5100 180");
        assertEquals("7 at 116 V16", soda(get(TILLS + "/T1/catalog").body())); // issued now, not counted twice
        assertEquals(1, Integer.parseInt(scalar("SELECT COUNT(*) FROM ledger.journal_entries WHERE reference = '" + closed.text("number") + "'")));
        expect(200, "maker", "POST", SHIFTS + "/" + id + "/post", null); // again: nothing new
        balances("4500 -300", "1200 420");
        refused(422, "pos.shift_closed", "maker", "POST", SALES, sale(id, "T1-0004", "1", "CASH", "116"));
        refused(422, "pos.shift_closed", "maker", "POST", SHIFTS + "/" + id + "/close", count("1230"));
        assertEquals(3, get(SHIFTS + "/" + id + "/sales").body().size());
        assertEquals(0, get(SHIFTS + "?openOnly=true").body().size());
    }

    private static String soda(tools.jackson.databind.JsonNode catalog) {
        for (var i : catalog.path("items")) {
            if (i.path("code").stringValue().equals("SODA")) {
                return i.path("quantity").decimalValue().stripTrailingZeros().toPlainString() + " at " + i.path("lastPrice").decimalValue().stripTrailingZeros().toPlainString() + " "
                    + i.path("lastTaxCode").stringValue();
            }
        }
        return "none";
    }

    /** Without pos.shifts.view_all a cashier has only the shifts in their own name. */
    private void ownShiftsOnly() {
        var shifts = context.getBean(ShiftService.class);
        var other = CurrentUser.runAs("maker", () -> shifts.list("T1", false).getFirst().id());
        as("cashier.two", () -> {
            assertEquals("pos.cashier_not_you", refusal(() -> shifts.open(new OpenShiftRequest("T1", "cashier.one", BigDecimal.ZERO))));
            assertEquals("pos.shift_not_yours", refusal(() -> shifts.get(other)));
            assertEquals("pos.shift_not_yours", refusal(() -> shifts.sales(other)));
            assertTrue(shifts.list(null, false).isEmpty());
        });
        as("Cashier.One", () -> assertEquals(1, shifts.list("t1", false).size()));
    }

    private static void as(String user, Runnable work) {
        var before = CurrentUser.get();
        CurrentUser.set(new CurrentUser.Caller(user, Set.of("pos.view", "pos.shifts.open"), "test", null));
        try {
            work.run();
        } finally {
            CurrentUser.set(before);
        }
    }

    private static String refusal(Runnable work) {
        try {
            work.run();
            return "none";
        } catch (DomainException e) {
            return e.error().code();
        }
    }

    /** More sold than the shop has: the money posts, the stock waits, and posting again after a receipt does the rest. */
    private void refusedThenPosted() throws Exception {
        var id = created(SHIFTS, shift("T1", "cashier.one", "0")).text("id");
        created(SALES, sale(id, "T1-0101", "9", "CASH", "1044"));
        var closed = expect(200, "maker", "POST", SHIFTS + "/" + id + "/close", count("1044"));
        assertFalse(closed.body().path("posted").booleanValue());
        assertTrue(closed.text("postingError").startsWith("Stock: "), closed.text("postingError"));
        balances("4500 -1200", "1010 1274", "1200 420");
        var stock = created("inv/stock-documents", "{'kind':'Receipt','date':'" + BusinessTime.today() + "','warehouseCode':'SHOP','contraAccountCode':'3000','reference':'MORE','lines':[{'itemCode':'SODA','quantity':10,'unitCost':60}]}");
        approve("checker", "inv/stock-documents/" + stock.text("id"));
        assertTrue(expect(200, "maker", "POST", SHIFTS + "/" + id + "/post", null).body().path("posted").booleanValue());
        balances("4500 -1200", "1010 1274", "1200 480", "5100 720");
    }

    private void twoAtOnce() throws Exception {
        created(TILLS, till("T2", "SHOP", "1010"));
        assertEquals(List.of(201, 409, 409, 409), four(() -> send("maker", "POST", SHIFTS, shift("T2", "cashier.two", "0")).status()));
        var id = get(SHIFTS + "?tillCode=T2&openOnly=true").body().get(0).path("id").stringValue();
        assertEquals(List.of(200, 200, 200, 201), four(() -> send("maker", "POST", SALES, sale(id, "T2-0001", "1", "CASH", "116")).status()));
        assertEquals(List.of(200, 422, 422, 422), four(() -> send("maker", "POST", SHIFTS + "/" + id + "/close", count("116")).status()));
        assertEquals(1, get(SHIFTS + "/" + id + "/sales").body().size());
        balances("4500 -1300", "1200 420");
    }

    private static List<Integer> four(Callable<Integer> call) throws Exception {
        try (var threads = Executors.newFixedThreadPool(4)) {
            var answers = new ArrayList<Integer>();
            for (var f : threads.invokeAll(List.of(call, call, call, call))) {
                answers.add(f.get());
            }
            return answers.stream().sorted().toList();
        }
    }

    private void keptByTheDatabase() throws Exception {
        for (var sql : List.of("UPDATE pos.shifts SET counted_cash = 1232 WHERE status = 'Closed'", "UPDATE pos.sales SET status = 'Completed' WHERE client_reference = 'T1-0002'",
            "UPDATE pos.sale_lines SET quantity = 1", "DELETE FROM pos.sale_payments")) {
            assertTrue(sqlRefused(sql), sql);
        }
        assertEquals(balance("1200"), d(scalar("SELECT SUM(value) FROM inv.stock_balances")));
        var settings = get("iam/settings").body().path("settings").toString();
        for (var key : List.of("Pos:RevenueAccountCode", "Pos:CostOfSalesAccountCode", "Pos:CashOverShortAccountCode")) {
            assertTrue(settings.contains(key), key);
        }
        assertEquals("Created", scalar("SELECT action FROM pos.audit_log WHERE entity_type = 'PosSale' ORDER BY changed_at LIMIT 1"));
    }
}
