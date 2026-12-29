package com.zen36.tax;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.sharedkernel.PayrollTaxSource;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.boot.test.context.TestConfiguration;
import org.springframework.context.annotation.Bean;
import org.springframework.test.context.TestPropertySource;

/** The .NET tax stories on the Java backend, same amounts: VAT over two months, certificates, amounts from payroll, the calendar and eTIMS. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,tax", "zen36.tax.pin=P000111222Z", "zen36.tax.etims.mode=Simulate", "zen36.tax.etims.max-attempts=1"})
class TaxApiTests extends ApiTest {

    /** Payroll of a client that has it: only the training levy for November. */
    @TestConfiguration
    static class Payroll {
        @Bean
        PayrollTaxSource payrollTaxes() { return (code, year, month) -> code.equals("NITA") && year == 2026 && month == 11 ? new BigDecimal("12345.60") : null; }
    }

    private Reply ok(String who, String method, String path, String json) throws Exception { return expect(200, who, method, path, json); }

    private Reply get(String path) throws Exception { return ok("maker", "GET", path, null); }

    private Reply created(String path, String json) throws Exception { return expect(201, "maker", "POST", path, json); }

    private String posted(String path, String json) throws Exception {
        var document = created(path, json);
        ok("checker", "POST", path + "/" + document.text("id") + "/approve", null);
        return document.text("number");
    }

    private Reply prepare(String code, int month) throws Exception { return ok("maker", "POST", "tax/returns", "{'obligationCode':'%s','year':2026,'month':%d}".formatted(code, month)); }

    private String invoice(String date, String... priceAndTax) throws Exception {
        var lines = new ArrayList<String>();
        for (var l : priceAndTax) {
            var p = l.split(" ");
            lines.add("{'description':'Work','incomeAccountCode':'4000','quantity':1,'unitPrice':%s,'taxCode':%s}".formatted(p[0], p.length > 1 ? "'" + p[1] + "'" : "null"));
        }
        return posted("ledger/ar/invoices", "{'customerCode':'C1','invoiceDate':'%s','description':'Sales','lines':[%s]}".formatted(date, String.join(",", lines)));
    }

    private String bill(String supplier, String theirs, String date, String price) throws Exception {
        return posted("ledger/ap/bills", ("{'supplierCode':'%s','supplierInvoiceNumber':'%s','billDate':'%s','description':'Stock','lines':[{'description':'Stock','expenseAccountCode':'5000',"
            + "'quantity':1,'unitPrice':%s,'taxCode':'S'}]}").formatted(supplier, theirs, date, price));
    }

    private static String certificate(String direction, String kind, String no, String date, String tax) {
        return "{'direction':'%s','kind':'%s','certificateNo':'%s','date':'%s','partyPin':'p051','partyName':'Acme Ltd','grossAmount':116000,'taxWithheld':%s}".formatted(direction, kind, no, date, tax);
    }

    @Test
    void tax_from_the_books_to_a_paid_return() throws Exception {
        accounts("1100 Asset", "1300 Asset", "2100 Liability", "2200 Liability", "4000 Income", "5000 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        for (var code : List.of("S 16", "Z 0", "E 0")) {
            var c = code.split(" ");
            created("ledger/tax-codes", "{'code':'%s','name':'Tax %s','rate':%s,'outputAccountCode':'2200','inputAccountCode':'1300'}".formatted(c[0], c[0], c[1]));
            ok("checker", "POST", "ledger/tax-codes/" + c[0] + "/approve", null);
        }
        created("ledger/ar/customers", "{'code':'C1','name':'Acme Ltd','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':30,'taxNumber':'P051'}");
        created("ledger/ap/suppliers", "{'code':'SUP1','name':'Stationers Ltd','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':30,'taxNumber':'P052'}");
        created("ledger/ap/suppliers", "{'code':'SUP2','name':'Jua Kali Works','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':30}");
        obligations();
        vat();
        certificatesAndPayroll();
        calendarAndReminders();
        etims();
    }

    private void obligations() throws Exception {
        assertEquals(9, ok("maker", "POST", "tax/obligations/kenya-defaults?startsOn=2026-10-14", null).body().size());
        assertEquals(9, ok("maker", "POST", "tax/obligations/kenya-defaults", null).body().size()); // nothing added twice
        refused(409, "tax.exists", "maker", "POST", "tax/obligations", "{'code':'vat','name':'Again','kind':'Vat','dueDay':20}");
        refused(400, "tax.invalid", "maker", "POST", "tax/obligations", "{'code':'X','name':'Late','kind':'Vat','dueDay':29}");
        refused(404, "tax.not_found", "maker", "PUT", "tax/obligations/NONE", "{'name':'x','dueDay':5,'isActive':true}");
        assertEquals("Manual", created("tax/obligations", "{'code':'LEVY','name':'Tourism levy','kind':'Manual','dueDay':10}").text("kind"));
        assertTrue(!ok("maker", "PUT", "tax/obligations/LEVY", "{'name':'Tourism levy','dueDay':10,'isActive':false}").body().get("isActive").asBoolean());
        assertEquals(List.of("4", "2026-10-01"), List.of(scalar("SELECT kind FROM tax.obligations WHERE code = 'PAYE'"), scalar("SELECT starts_on FROM tax.obligations WHERE code = 'PAYE'")));
        assertEquals("4", scalar("SELECT new_values->>'Kind' FROM tax.audit_log WHERE entity_type = 'TaxObligation' AND new_values->>'Code' = 'PAYE'")); // the number .NET writes
    }

    private void vat() throws Exception {
        bill("SUP1", "S-77", "2026-10-12", "25000");
        var invoice = invoice("2026-11-03", "100000 S", "50000 Z", "20000 E", "999");
        var noPin = bill("SUP2", "X-1", "2026-11-08", "40000");
        bill("SUP1", "S-90", "2026-11-09", "10000");
        refused(400, "tax.invalid", "maker", "POST", "tax/returns", "{'obligationCode':'VAT','year':2026,'month':9}"); // before the first month to file
        var ahead = LocalDate.now(java.time.ZoneOffset.UTC);
        refused(422, "tax.period_open", "maker", "POST", "tax/returns", "{'obligationCode':'VAT','year':%d,'month':%d}".formatted(ahead.getYear(), ahead.getMonthValue()));

        var october = prepare("VAT", 10);
        assertEquals(List.of(d("0"), d("4000")), List.of(october.number("payable"), october.number("creditCarriedForward")));
        created("tax/certificates", certificate("Received", "Vat", "WV-1", "2026-11-15", "2000"));
        var warnings = prepare("VAT", 11).body().get("warnings").toString();
        assertTrue(warnings.contains("2026-10") && warnings.contains(noPin), warnings);

        ok("maker", "POST", "tax/returns/VAT/2026/10/file", "{'acknowledgementNo':'KRA-ACK-1'}");
        assertTrue(get("tax/returns/VAT/2026/11").body().get("changed").asBoolean()); // October's credit counts now
        var november = prepare("VAT", 11);
        var expected = List.of("taxableSales 100000", "zeroRatedSales 50000", "exemptSales 20000", "outputTax 16000", "taxablePurchases 50000", "inputTax 8000", "withholdingCredits 2000",
            "creditBroughtForward 4000", "payable 2000", "creditCarriedForward 0");
        for (var e : expected) {
            assertEquals(d(e.split(" ")[1]), november.number(e.split(" ")[0]), e);
        }

        refused(422, "tax.return_not_filed", "maker", "POST", "tax/returns/VAT/2026/11/pay", "{'paymentReference':'PRN-1','paidOn':'2026-12-15'}");
        refused(400, "tax.invalid", "maker", "POST", "tax/returns/VAT/2026/11/file", "{'acknowledgementNo':' '}");
        invoice("2026-11-27", "1000 S"); // posted late
        refused(422, "tax.figures_changed", "maker", "POST", "tax/returns/VAT/2026/11/file", "{'acknowledgementNo':'KRA-ACK-2'}");
        assertEquals(d("2160"), prepare("VAT", 11).number("payable"));
        var documents = get("tax/returns/VAT/2026/11/documents").body();
        assertEquals(List.of("S", "Z", "E"), documents.valueStream().filter(r -> r.get("number").asString().equals(invoice)).map(r -> r.get("taxCode").asString()).toList());
        assertEquals(6, documents.size());
        assertEquals("maker", ok("maker", "POST", "tax/returns/VAT/2026/11/file", "{'acknowledgementNo':'KRA-ACK-2'}").text("filedBy"));
        refused(422, "tax.return_filed", "maker", "POST", "tax/returns", "{'obligationCode':'VAT','year':2026,'month':11}");
        refused(422, "tax.return_filed", "maker", "POST", "tax/certificates", certificate("Received", "Vat", "WV-2", "2026-11-20", "200"));
        refused(400, "tax.invalid", "maker", "POST", "tax/returns/VAT/2026/11/pay", "{'paymentReference':'PRN-1','paidOn':'2099-01-01'}");
        assertEquals("Paid", ok("maker", "POST", "tax/returns/VAT/2026/11/pay", "{'paymentReference':'PRN-1','paidOn':'2026-12-15'}").text("status"));
        refused(400, "tax.invalid", "maker", "POST", "tax/returns/VAT/2026/11/pay", "{'paymentReference':'PRN-2','paidOn':'2026-12-15'}");
        invoice("2026-11-28", "500 S");
        assertTrue(get("tax/returns/vat/2026/11").body().get("changed").asBoolean()); // the books moved on after it was filed: shown, not hidden
        refused(404, "tax.not_found", "maker", "GET", "tax/returns/VAT/2026/1", null);
        assertTrue(sqlRefused("UPDATE tax.returns SET payable = 1 WHERE obligation_code = 'VAT'"));
        assertTrue(sqlRefused("UPDATE tax.obligations SET kind = 4 WHERE code = 'VAT'"));
    }

    private void certificatesAndPayroll() throws Exception {
        refused(400, "tax.invalid", "maker", "POST", "tax/certificates", certificate("Issued", "IncomeTax", "WT-1", "2026-11-10", "116001"));
        var wrong = created("tax/certificates", certificate("Issued", "IncomeTax", "WT-1", "2026-11-10", "50000")).text("id");
        refused(409, "tax.exists", "maker", "POST", "tax/certificates", certificate("Issued", "IncomeTax", "WT-1", "2026-11-10", "5000"));
        refused(400, "tax.invalid", "maker", "POST", "tax/certificates/" + wrong + "/void", "{'reason':' '}");
        assertEquals("maker", ok("maker", "POST", "tax/certificates/" + wrong + "/void", "{'reason':'Wrong amount'}").text("voidedBy"));
        refused(400, "tax.invalid", "maker", "POST", "tax/certificates/" + wrong + "/void", "{'reason':'Again'}");
        var right = created("tax/certificates", certificate("Issued", "IncomeTax", "WT-1", "2026-11-10", "5000")).text("id"); // the number is free again
        created("tax/certificates", certificate("Received", "IncomeTax", "WT-9", "2026-11-11", "2500"));
        assertEquals(d("5000"), prepare("WHT", 11).number("payable")); // only what we withheld, the voided one left out
        ok("maker", "POST", "tax/returns/WHT/2026/11/file", "{'acknowledgementNo':'ACK'}");
        refused(422, "tax.return_filed", "maker", "POST", "tax/certificates/" + right + "/void", "{'reason':'Late'}");
        assertEquals(4, get("tax/certificates?year=2026").body().size()); // the voided one is still on record
        assertEquals(2, get("tax/certificates?year=2026&month=11&direction=Received").body().size());
        expect(400, "maker", "GET", "tax/certificates", null);
        assertTrue(sqlRefused("UPDATE tax.withholding_certificates SET tax_withheld = 1"));

        assertEquals(d("12345.6"), get("tax/returns/NITA/2026/11/payroll-amount").number("amount"));
        assertEquals(d("12345.6"), prepare("NITA", 11).number("payable")); // no amount given: payroll's
        assertEquals(d("100"), ok("maker", "POST", "tax/returns", "{'obligationCode':'NITA','year':2026,'month':11,'amount':100}").number("payable"));
        assertNull(get("tax/returns/NSSF/2026/11/payroll-amount").text("amount"));
        refused(400, "tax.invalid", "maker", "POST", "tax/returns", "{'obligationCode':'NSSF','year':2026,'month':11}");
        assertEquals(0, get("tax/returns/NITA/2026/11/documents").body().size());
        assertEquals(List.of("NITA", "VAT", "WHT", "VAT"), get("tax/returns?year=2026").body().valueStream().map(r -> r.get("obligationCode").asString()).toList());
    }

    private void calendarAndReminders() throws Exception {
        var calendar = get("tax/calendar?year=2026").body();
        assertEquals(9 * 3, calendar.size()); // October to December, the switched-off levy left out
        assertEquals(List.of("Filed", "Paid", "Filed", "2026-12-20"), List.of(status(calendar, "VAT", 10, "status"), status(calendar, "VAT", 11, "status"),
            status(calendar, "WHT", 11, "status"), status(calendar, "VAT", 11, "dueDate")));
        get("tax/calendar");
        expect(400, "maker", "GET", "tax/calendar?year=99999", null);

        var due = context.getBeansOfType(Reminders.class).values().stream().flatMap(r -> r.due(LocalDate.of(2026, 12, 5)).stream()).toList();
        // Due by the 12th and not filed; VAT and turnover tax for November are due on the 20th. October's are at most a month late.
        assertEquals(List.of("AHL", "NITA", "NSSF", "PAYE", "SHIF", "WHVAT"), due.stream().filter(r -> r.number().equals("2026-11")).map(r -> r.id().split(":")[0]).toList());
        assertEquals("tax.returns.file", due.getFirst().permission());
        assertTrue(due.stream().noneMatch(r -> r.id().equals("VAT:2026-10")));
    }

    private static String status(tools.jackson.databind.JsonNode calendar, String code, int month, String field) {
        return calendar.valueStream().filter(c -> c.get("obligationCode").asString().equals(code) && c.get("period").asString().endsWith("-" + month)).findFirst().orElseThrow().get(field).asString();
    }

    private void etims() throws Exception {
        var setup = get("tax/etims/setup");
        assertEquals(List.of("true", "true", "P000111222Z", "1"), List.of(setup.text("enabled"), setup.text("simulated"), setup.text("pin"), setup.text("maxAttempts")));
        var month = "{'from':'2026-11-01','to':'2026-11-30'}";
        assertEquals(d("3"), ok("maker", "POST", "tax/etims/queue", month).number("queued"));
        assertEquals(d("3"), ok("maker", "POST", "tax/etims/queue", month).number("alreadyQueued"));
        refused(400, "tax.invalid", "maker", "POST", "tax/etims/queue", "{'from':'2026-11-30','to':'2026-11-01'}");
        // One that the ledger does not have: it fails, the others go through.
        assertTrue(!sqlRefused("INSERT INTO tax.etims_documents (id, document_number, date, customer_name, net, tax, status, attempts, created_by, created_at) "
            + "VALUES (gen_random_uuid(), 'INV-GONE', '2026-11-02', 'Beta', 1000, 160, 1, 0, 'test', now())"));
        var sent = ok("maker", "POST", "tax/etims/send", null);
        assertEquals(List.of(d("3"), d("1")), List.of(sent.number("sent"), sent.number("failed")));
        assertTrue(sent.body().get("errors").get(0).asString().contains("no longer posted"));
        assertEquals(d("0"), ok("maker", "POST", "tax/etims/send", null).number("failed")); // given up after one attempt
        assertEquals(d("1"), ok("maker", "POST", "tax/etims/retry", null).number("retried"));
        assertEquals(d("1"), ok("maker", "POST", "tax/etims/send", null).number("failed"));
        var list = get("tax/etims?status=Sent&from=2026-11-01").body();
        assertEquals(3, list.size());
        assertTrue(list.get(0).get("controlNumber").asString().startsWith("SIM-20261103-"));
        assertEquals("170999", list.get(0).get("net").decimalValue().stripTrailingZeros().toPlainString());
        assertTrue(sqlRefused("DELETE FROM tax.etims_documents"));
        assertTrue(sqlRefused("UPDATE tax.etims_documents SET status = 1 WHERE status = 2"));
    }
}
