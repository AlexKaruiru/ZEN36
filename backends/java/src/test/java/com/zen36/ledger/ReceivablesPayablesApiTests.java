package com.zen36.ledger;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.TaxRegister;
import java.time.LocalDate;
import java.util.List;
import org.junit.jupiter.api.Test;

/** The .NET ReceivablesPayablesApiTests on the Java backend, plus foreign-currency gains and losses and the module contracts. */
class ReceivablesPayablesApiTests extends ApiTest {

    private Reply ok(String who, String path, String json) throws Exception { return expect(200, who, "POST", path, json); }

    private Reply created(String path, String json) throws Exception { return expect(201, "maker", "POST", path, json); }

    private static String invoice(String customer, String date, String price, String tax) {
        return "{'customerCode':'" + customer + "','invoiceDate':'" + date + "','reference':'PO-" + customer + "','description':'Consulting','lines':"
            + "[{'description':'Days','incomeAccountCode':'4000','quantity':2,'unitPrice':" + price + ",'taxCode':" + tax + "}]}";
    }

    private static String bill(String supplier, String number, String date, String price, String tax) {
        return "{'supplierCode':'" + supplier + "','supplierInvoiceNumber':'" + number + "','billDate':'" + date + "','description':'Stationery','lines':"
            + "[{'description':'Paper','expenseAccountCode':'5000','quantity':1,'unitPrice':" + price + ",'taxCode':" + tax + "}]}";
    }

    @Test
    void invoices_bills_receipts_and_payments() throws Exception {
        accounts("1010 Asset", "1100 Asset", "1300 Asset", "2100 Liability", "2200 Liability", "4000 Income", "5000 Expense", "7000 Income");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        created("ledger/currencies", "{'code':'USD','name':'US dollar','decimalPlaces':2,'isBase':false}");
        created("ledger/tax-codes", "{'code':'V16','name':'VAT 16%','rate':16,'outputAccountCode':'2200','inputAccountCode':'1300'}");
        ok("checker", "ledger/tax-codes/V16/approve", null);
        receivables();
        payables();
        foreignCurrency();
        contracts();
    }

    private void receivables() throws Exception {
        created("ledger/ar/customers", "{'code':'C1','name':'Acme Ltd','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':30,'creditLimit':10000,'taxNumber':'P051234567X'}");
        refused(409, "ledger.customer_code_taken", "maker", "POST", "ledger/ar/customers", "{'code':'c1','name':'Again','currencyCode':'KES','receivableAccountCode':'1100'}");
        refused(422, "ledger.account_wrong_type", "maker", "POST", "ledger/ar/customers", "{'code':'C9','name':'X','currencyCode':'KES','receivableAccountCode':'2100'}");
        var draft = created("ledger/ar/invoices", invoice("C1", "2026-12-10", "1000", "'V16'"));
        assertEquals(List.of(d("2320"), "2027-01-09", "INV-000001"), List.of(draft.number("grossTotal"), draft.text("dueDate"), draft.text("number")));
        var id = draft.text("id");
        refused(422, "audit.maker_cannot_check", "maker", "POST", "ledger/ar/invoices/" + id + "/approve", "{'remarks':'mine'}");
        var receipt = "{'customerCode':'C1','receiptDate':'2026-12-20','amount':%s,'bankAccountCode':'1010','reference':'MPESA','allocations':[{'invoiceId':'" + id + "','amount':%s}]}";
        refused(422, "ledger.invoice_not_posted", "maker", "POST", "ledger/ar/receipts", receipt.formatted("100", "100"));
        var posted = ok("checker", "ledger/ar/invoices/" + id + "/approve", "{'remarks':'ok'}");
        assertEquals(List.of("1100 2320 0", "2200 0 320", "4000 0 2000"), journalLines(posted.text("journalId")));
        refused(409, "audit.wrong_status", "checker", "POST", "ledger/ar/invoices/" + id + "/approve", null);
        refused(422, "ledger.credit_limit_exceeded", "maker", "POST", "ledger/ar/invoices", invoice("C1", "2026-12-11", "4500", "null"));

        refused(422, "ledger.allocation_too_large", "maker", "POST", "ledger/ar/receipts", receipt.formatted("3000", "3000"));
        refused(400, "ledger.allocations_exceed_receipt", "maker", "POST", "ledger/ar/receipts", receipt.formatted("100", "200"));
        var paid = created("ledger/ar/receipts", receipt.formatted("1500", "1500")).text("id");
        var rival = created("ledger/ar/receipts", receipt.formatted("2000", "2000")).text("id"); // fits today, not after the first posts
        assertEquals(List.of("1010 1500 0", "1100 0 1500"), journalLines(ok("checker", "ledger/ar/receipts/" + paid + "/approve", null).text("journalId")));
        refused(422, "ledger.allocation_too_large", "checker", "POST", "ledger/ar/receipts/" + rival + "/approve", null);
        assertEquals("Pending", expect(200, "maker", "GET", "ledger/ar/receipts/" + rival, null).text("status")); // the refusal changed nothing
        var after = expect(200, "maker", "GET", "ledger/ar/invoices/" + id, null);
        assertEquals(List.of(d("1500"), d("820")), List.of(after.number("amountPaid"), after.number("outstanding")));
        assertEquals(1, expect(200, "maker", "GET", "ledger/ar/invoices?customer=c1&openOnly=true", null).body().size());
        var aging = expect(200, "maker", "GET", "ledger/ar/aging?asOf=2027-02-15", null).body().get(0);
        assertEquals(0, aging.get("days31To60").decimalValue().compareTo(d("820")));

        var rejected = created("ledger/ar/invoices", invoice("C1", "2026-12-12", "10", "null")).text("id");
        assertEquals(null, ok("checker", "ledger/ar/invoices/" + rejected + "/reject", "{'remarks':'wrong price'}").text("journalId"));
        refused(409, "audit.wrong_status", "checker", "POST", "ledger/ar/invoices/" + rejected + "/approve", null);
        refused(422, "ledger.account_not_found", "maker", "POST", "ledger/ar/invoices", invoice("C1", "2026-12-12", "10", "null").replace("'4000'", "'9999'"));
        refused(404, "ledger.customer_not_found", "maker", "POST", "ledger/ar/invoices", invoice("NOPE", "2026-12-12", "10", "null"));

        assertTrue(sqlRefused("UPDATE ledger.ar_invoices SET gross_total = 1 WHERE number = 'INV-000001'"));
        assertTrue(sqlRefused("UPDATE ledger.ar_invoice_lines SET unit_price = 1"));
        assertTrue(sqlRefused("DELETE FROM ledger.ar_receipt_allocations"));
        assertTrue(sqlRefused("UPDATE ledger.customers SET currency_code = 'USD' WHERE code = 'C1'"));
        assertFalse(sqlRefused("UPDATE ledger.customers SET payment_terms_days = 45 WHERE code = 'C1'"));
    }

    private void payables() throws Exception {
        created("ledger/ap/suppliers", "{'code':'S1','name':'Office Supplies Ltd','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':14,'taxNumber':'P059876543Y'}");
        var draft = created("ledger/ap/bills", bill("S1", "OS-1001", "2026-12-05", "5000", "'V16'"));
        assertEquals(List.of(d("5800"), "2026-12-19", "OS-1001"), List.of(draft.number("grossTotal"), draft.text("dueDate"), draft.text("supplierInvoiceNumber")));
        refused(409, "ledger.bill_duplicate", "maker", "POST", "ledger/ap/bills", bill("S1", " OS-1001 ", "2026-12-06", "10", "null"));
        var id = draft.text("id");
        assertEquals(List.of("1300 800 0", "2100 0 5800", "5000 5000 0"), journalLines(ok("checker", "ledger/ap/bills/" + id + "/approve", null).text("journalId")));
        var payment = created("ledger/ap/payments", "{'supplierCode':'S1','paymentDate':'2026-12-19','amount':5800,'bankAccountCode':'1010','reference':'EFT-9','allocations':[{'billId':'"
            + id + "','amount':5800}]}").text("id");
        assertEquals(List.of("1010 0 5800", "2100 5800 0"), journalLines(ok("checker", "ledger/ap/payments/" + payment + "/approve", null).text("journalId")));
        assertEquals(0, expect(200, "maker", "GET", "ledger/ap/bills/" + id, null).number("outstanding").signum());
        assertEquals(0, expect(200, "maker", "GET", "ledger/ap/bills?supplier=S1&openOnly=true", null).body().size());
        expect(200, "maker", "GET", "ledger/ap/aging?asOf=2026-12-31", null);
        assertTrue(sqlRefused("DELETE FROM ledger.ap_bills WHERE supplier_code = 'S1'"));
        assertTrue(sqlRefused("UPDATE ledger.ap_payments SET amount = 1 WHERE supplier_code = 'S1'"));
    }

    /** Booked at 130, settled at 135: a gain on what we receive, a loss on what we pay. */
    private void foreignCurrency() throws Exception {
        for (var r : List.of("2026-12-01 130", "2026-12-15 135")) {
            var id = created("ledger/exchange-rates", "{'currencyCode':'USD','rateDate':'" + r.split(" ")[0] + "','rate':" + r.split(" ")[1] + "}").text("id");
            ok("checker", "ledger/exchange-rates/" + id + "/approve", null);
        }
        created("ledger/ar/customers", "{'code':'US1','name':'US client','currencyCode':'USD','receivableAccountCode':'1100','paymentTermsDays':0}");
        var invoice = created("ledger/ar/invoices", invoice("US1", "2026-12-02", "50", "null")).text("id");
        ok("checker", "ledger/ar/invoices/" + invoice + "/approve", null);
        var receipt = created("ledger/ar/receipts", "{'customerCode':'US1','receiptDate':'2026-12-16','amount':120,'bankAccountCode':'1010','allocations':[{'invoiceId':'" + invoice
            + "','amount':100}]}");
        assertEquals(d("20"), receipt.number("unallocated"));
        // 100 x 130 clears the invoice, the 20 on account stays at 135.
        assertEquals(List.of("1010 16200 0", "1100 0 15700", "7000 0 500"), journalLines(ok("checker", "ledger/ar/receipts/" + receipt.text("id") + "/approve", null).text("journalId")));

        created("ledger/ap/suppliers", "{'code':'US2','name':'US supplier','currencyCode':'USD','payableAccountCode':'2100','paymentTermsDays':0}");
        var bill = created("ledger/ap/bills", bill("US2", "A1", "2026-12-02", "100", "null")).text("id");
        ok("checker", "ledger/ap/bills/" + bill + "/approve", null);
        var payment = created("ledger/ap/payments", "{'supplierCode':'US2','paymentDate':'2026-12-16','amount':100,'bankAccountCode':'1010','allocations':[{'billId':'" + bill
            + "','amount':100}]}").text("id");
        assertEquals(List.of("1010 0 13500", "2100 13000 0", "7000 500 0"), journalLines(ok("checker", "ledger/ap/payments/" + payment + "/approve", null).text("journalId")));
    }

    /** What other modules see through ledger.contracts. */
    private void contracts() throws Exception {
        var receivables = context.getBean(Receivables.class);
        assertEquals("Acme Ltd", receivables.customer("c1").name());
        assertEquals("INV-000001", receivables.findInvoice("C1", "PO-C1").number());
        assertEquals("BILL-000001", context.getBean(Payables.class).findBill("S1", "OS-1001").number());
        var register = context.getBean(TaxRegister.class).taxDocuments(LocalDate.of(2026, 12, 1), LocalDate.of(2026, 12, 31));
        assertEquals(4, register.size()); // posted only: 2 invoices, 2 bills
        var sale = register.stream().filter(t -> t.number().equals("INV-000001")).findFirst().orElseThrow();
        assertEquals(List.of("P051234567X", d("16"), d("2000"), d("320")), List.of(sale.partyPin(), sale.lines().getFirst().taxRate().stripTrailingZeros(),
            sale.lines().getFirst().net().stripTrailingZeros(), sale.lines().getFirst().tax().stripTrailingZeros()));
    }
}
