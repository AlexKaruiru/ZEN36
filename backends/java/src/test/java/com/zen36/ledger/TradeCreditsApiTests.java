package com.zen36.ledger;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.contracts.Receivables;
import com.zen36.ledger.contracts.TaxRegister;
import com.zen36.ledger.contracts.TradeNoteBooking;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import org.junit.jupiter.api.Test;

/**
 * The .NET TradeCreditsApiTests on the Java backend (same stories, same amounts), with correcting waiting documents, the journal list and a
 * reconciliation in the past. After every story the parties' accounts in the ledger must equal what the documents say is owed.
 */
class TradeCreditsApiTests extends ApiTest {

    private Reply ok(String who, String method, String path, String json) throws Exception { return expect(200, who, method, path, json); }

    private Reply created(String path, String json) throws Exception { return expect(201, "maker", "POST", path, json); }

    private Reply posted(String path, String json) throws Exception { return ok("checker", "POST", path + "/" + created(path, json).text("id") + "/approve", null); }

    private Reply get(String path) throws Exception { return ok("maker", "GET", path, null); }

    private static String q(String value) { return value == null ? "null" : "'" + value + "'"; }

    private static String invoiceJson(String customer, String price, String date, String tax) {
        return "{'customerCode':'%s','invoiceDate':'%s','description':'Work','lines':[{'description':'Work','incomeAccountCode':'4000','quantity':1,'unitPrice':%s,'taxCode':%s}]}"
            .formatted(customer, date, price, q(tax));
    }

    private Reply invoice(String customer, String price, String date, String tax) throws Exception { return posted("ledger/ar/invoices", invoiceJson(customer, price, date, tax)); }

    private static String receiptJson(String customer, String amount, String date, String invoice, String used) {
        return "{'customerCode':'%s','receiptDate':'%s','amount':%s,'bankAccountCode':'1010','reference':'MPESA','allocations':[%s]}".formatted(customer, date, amount,
            invoice == null ? "" : "{'invoiceId':'" + invoice + "','amount':" + used + "}");
    }

    private static String note(String party, String document, String price, String date, String account, String tax, String theirs) {
        return ("{'partyCode':'%s','date':'%s','documentId':%s,'partyNumber':%s,'description':'Goods returned','lines':[{'description':'Returned','accountCode':'%s',"
            + "'quantity':1,'unitPrice':%s,'taxCode':%s}]}").formatted(party, date, q(document), q(theirs), account, price, q(tax));
    }

    private static String use(String kind, String source, String document, String amount, String date) {
        return "{'kind':'%s','sourceId':'%s','date':'%s','allocations':[{'documentId':'%s','amount':%s}]}".formatted(kind, source, date, document, amount);
    }

    private static String refund(String kind, String source, String amount, String date) {
        return "{'kind':'%s','sourceId':'%s','date':'%s','amount':%s,'bankAccountCode':'1010','reference':'EFT-1'}".formatted(kind, source, date, amount);
    }

    private void customer(String code, String currency, String account) throws Exception {
        created("ledger/ar/customers", "{'code':'%s','name':'%s','currencyCode':'%s','receivableAccountCode':'%s','paymentTermsDays':30,'taxNumber':'P051234567X','email':'pay@%s.example.com'}"
            .formatted(code, code, currency, account, code.toLowerCase()));
    }

    private static void ledgerAgrees() throws Exception {
        var receivable = scalar("SELECT trim_scale(coalesce(sum(l.debit - l.credit), 0)) FROM ledger.journal_lines l WHERE l.account_code IN ('1100', '1110')");
        assertEquals(scalar("""
            SELECT trim_scale((SELECT coalesce(sum((gross_total - amount_paid) * exchange_rate), 0) FROM ledger.ar_invoices WHERE journal_id IS NOT NULL)
              - (SELECT coalesce(sum((r.amount - r.credit_used - coalesce((SELECT sum(a.amount) FROM ledger.ar_receipt_allocations a WHERE a.ar_receipt_id = r.id), 0)) * r.exchange_rate), 0)
                   FROM ledger.ar_receipts r WHERE r.journal_id IS NOT NULL)
              - (SELECT coalesce(sum((gross_total - credit_used) * exchange_rate), 0) FROM ledger.trade_notes WHERE journal_id IS NOT NULL AND side = 'Receivable'))
            """), receivable);
        var payable = scalar("SELECT trim_scale(coalesce(sum(l.credit - l.debit), 0)) FROM ledger.journal_lines l WHERE l.account_code = '2100'");
        assertEquals(scalar("""
            SELECT trim_scale((SELECT coalesce(sum((gross_total - amount_paid) * exchange_rate), 0) FROM ledger.ap_bills WHERE journal_id IS NOT NULL)
              - (SELECT coalesce(sum((p.amount - p.credit_used - coalesce((SELECT sum(a.amount) FROM ledger.ap_payment_allocations a WHERE a.ap_payment_id = p.id), 0)) * p.exchange_rate), 0)
                   FROM ledger.ap_payments p WHERE p.journal_id IS NOT NULL)
              - (SELECT coalesce(sum((gross_total - credit_used) * exchange_rate), 0) FROM ledger.trade_notes WHERE journal_id IS NOT NULL AND side = 'Payable'))
            """), payable);
    }

    @Test
    void notes_refunds_credit_and_corrections() throws Exception {
        accounts("1010 Asset", "1100 Asset", "1110 Asset", "1300 Asset", "2100 Liability", "2200 Liability", "4000 Income", "5000 Expense", "7000 Income");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        created("ledger/currencies", "{'code':'USD','name':'US dollar','decimalPlaces':2,'isBase':false}");
        created("ledger/tax-codes", "{'code':'V16','name':'VAT 16%','rate':16,'outputAccountCode':'2200','inputAccountCode':'1300'}");
        ok("checker", "POST", "ledger/tax-codes/V16/approve", null);
        for (var r : List.of("2026-12-01 100", "2026-12-10 110", "2026-12-20 120")) {
            posted("ledger/exchange-rates", "{'currencyCode':'USD','rateDate':'" + r.split(" ")[0] + "','rate':" + r.split(" ")[1] + "}");
        }
        customerNote();
        ledgerAgrees();
        corrections();
        ledgerAgrees();
        twoAtOnce();
        ledgerAgrees();
        foreign();
        ledgerAgrees();
        suppliers();
        ledgerAgrees();
        otherModules();
        ledgerAgrees();
        reconciliationInThePast();
        journals();
    }

    private void customerNote() throws Exception {
        customer("C1", "KES", "1100");
        assertEquals("pay@c1.example.com", get("ledger/ar/customers/C1").text("email"));
        expect(400, "maker", "PUT", "ledger/ar/customers/C1", "{'name':'C1','paymentTermsDays':30,'email':'not an address'}");
        var invoice = invoice("C1", "1000", "2026-12-05", "V16").text("id"); // 1,160
        posted("ledger/ar/receipts", receiptJson("C1", "800", "2026-12-06", invoice, "800")); // 360 still owed

        // One person enters, another approves; nothing happens to the invoice before that.
        var entered = created("ledger/ar/credit-notes", note("C1", invoice, "500", "2026-12-12", "4000", "V16", null));
        assertEquals(List.of(d("580"), d("0"), "Pending"), List.of(entered.number("grossTotal"), entered.number("available"), entered.text("status")));
        var path = "ledger/ar/credit-notes/" + entered.text("id");
        refused(422, "audit.maker_cannot_check", "maker", "POST", path + "/approve", null);
        assertEquals(d("360"), get("ledger/ar/invoices/" + invoice).number("outstanding"));
        var note = ok("checker", "POST", path + "/approve", "{'remarks':'ok'}");
        assertEquals(List.of("CN-000001", d("220")), List.of(note.text("number"), note.number("available")));
        assertEquals(List.of("1100 0 580", "2200 80 0", "4000 500 0"), journalLines(note.text("journalId")));
        var after = get("ledger/ar/invoices/" + invoice);
        assertEquals(List.of(d("0"), d("580")), List.of(after.number("outstanding"), after.number("amountCredited")));
        refused(422, "ledger.note_too_large", "maker", "POST", "ledger/ar/credit-notes", note("C1", invoice, "581", "2026-12-12", "4000", null, null));

        // 100 of the 220 goes to another invoice, at once; then no more than is left can be used.
        var id = note.text("id");
        var next = invoice("C1", "300", "2026-12-05", null).text("id");
        assertEquals(d("120"), ok("maker", "POST", "ledger/ar/credits/use", use("Note", id, next, "100", "2026-12-15")).number("available"));
        assertEquals(d("200"), get("ledger/ar/invoices/" + next).number("outstanding"));
        refused(422, "ledger.credit_too_small", "maker", "POST", "ledger/ar/credits/use", use("Note", id, next, "121", "2026-12-15"));
        refused(422, "ledger.date_before", "maker", "POST", "ledger/ar/credits/use", use("Note", id, next, "1", "2026-12-11"));
        customer("C9", "KES", "1100");
        var others = invoice("C9", "50", "2026-12-05", null).text("id");
        refused(422, "ledger.document_of_another_party", "maker", "POST", "ledger/ar/credits/use", use("Note", id, others, "10", "2026-12-15"));

        // The rest is paid back. A second refund entered meanwhile finds nothing left.
        var second = created("ledger/ar/refunds", refund("Note", id, "60", "2026-12-15")).text("id");
        var refund = posted("ledger/ar/refunds", refund("Note", id, "120", "2026-12-15"));
        assertEquals(List.of("1010 0 120", "1100 120 0"), journalLines(refund.text("journalId")));
        refused(422, "ledger.credit_too_small", "checker", "POST", "ledger/ar/refunds/" + second + "/approve", null);
        assertEquals("Rejected", ok("checker", "POST", "ledger/ar/refunds/" + second + "/reject", "{'remarks':'gone'}").text("status"));
        assertEquals(0, get("ledger/ar/credits?customer=C1").body().size());
        assertEquals(3, get("ledger/ar/credits/uses?recordId=" + id).body().size()); // 360 on its invoice, 100, 120
        assertEquals(1, get("ledger/ar/credit-notes?documentId=" + invoice).body().size());
        assertEquals(0, get("ledger/ap/debit-notes").body().size()); // not on the other side
        refused(404, "ledger.note_not_found", "maker", "GET", "ledger/ap/debit-notes/" + id, null);
        assertTrue(sqlRefused("UPDATE ledger.trade_notes SET net_total = 1, gross_total = 81"));
        assertTrue(sqlRefused("DELETE FROM ledger.trade_note_lines"));
        assertTrue(sqlRefused("DELETE FROM ledger.credit_uses"));
    }

    private void corrections() throws Exception {
        customer("C2", "KES", "1100");
        // An invoice: other lines, same number, and whoever saw the old one cannot approve the new one unseen.
        var first = created("ledger/ar/invoices", invoiceJson("C2", "40", "2026-12-05", null));
        var path = "ledger/ar/invoices/" + first.text("id");
        Thread.sleep(5);
        var second = ok("other", "PUT", path, invoiceJson("C2", "400", "2026-12-06", null));
        assertEquals(List.of(first.text("number"), d("400"), "other", 1), List.of(second.text("number"), second.number("grossTotal"), second.text("changedBy"), second.body().get("lines").size()));
        refused(409, "audit.changed_since_seen", "checker", "POST", path + "/approve", "{'changedAt':'" + first.text("changedAt") + "'}");
        refused(422, "audit.maker_cannot_check", "other", "POST", path + "/approve", null);
        ok("checker", "POST", path + "/approve", "{'changedAt':'" + second.text("changedAt") + "'}");
        refused(409, "audit.wrong_status", "maker", "PUT", path, invoiceJson("C2", "1", "2026-12-06", null));

        // A note corrected to cancel the whole invoice.
        var entered = created("ledger/ar/credit-notes", note("C2", null, "50", "2026-12-12", "4000", null, null));
        var notePath = "ledger/ar/credit-notes/" + entered.text("id");
        var corrected = ok("other", "PUT", notePath, note("C2", first.text("id"), "400", "2026-12-12", "4000", null, null));
        assertEquals(List.of(entered.text("number"), first.text("number")), List.of(corrected.text("number"), corrected.text("documentNumber")));
        assertEquals(d("0"), ok("maker", "POST", notePath + "/approve", null).number("available"));
        assertEquals(d("0"), get(path).number("outstanding"));

        // A receipt, a payment, a bill and a bank entry.
        var open = invoice("C2", "90", "2026-12-05", null).text("id");
        var receipt = created("ledger/ar/receipts", receiptJson("C2", "50", "2026-12-06", open, "50")).text("id");
        assertEquals(d("10"), ok("maker", "PUT", "ledger/ar/receipts/" + receipt, receiptJson("C2", "100", "2026-12-06", open, "90")).number("unallocated"));
        ok("checker", "POST", "ledger/ar/receipts/" + receipt + "/approve", null);
        assertEquals(d("0"), get("ledger/ar/invoices/" + open).number("outstanding"));
        created("ledger/bank/accounts", "{'code':'KCB','name':'KCB main','glAccountCode':'1010'}");
        var entry = "{'bankAccountCode':'KCB','kind':'Payment','entryDate':'2026-12-31','amount':%s,'counterAccountCode':'5000','description':'Charges'}";
        var bank = created("ledger/bank/entries", entry.formatted("20"));
        assertEquals(List.of(bank.text("number"), d("25")), List.of(ok("maker", "PUT", "ledger/bank/entries/" + bank.text("id"), entry.formatted("25")).text("number"),
            get("ledger/bank/entries/" + bank.text("id")).number("amount")));
        assertEquals(List.of("1010 0 25", "5000 25 0"), journalLines(ok("checker", "POST", "ledger/bank/entries/" + bank.text("id") + "/approve", null).text("journalId")));
    }

    private void twoAtOnce() throws Exception {
        customer("C3", "KES", "1100");
        var receipt = posted("ledger/ar/receipts", receiptJson("C3", "100", "2026-12-06", null, null)).text("id");
        var one = invoice("C3", "100", "2026-12-05", null).text("id");
        var two = invoice("C3", "100", "2026-12-05", null).text("id");
        try (var pool = Executors.newFixedThreadPool(2)) {
            var calls = List.<Callable<Integer>>of(
                () -> send("maker", "POST", "ledger/ar/credits/use", use("Settlement", receipt, one, "100", "2026-12-15")).status(),
                () -> send("maker", "POST", "ledger/ar/credits/use", use("Settlement", receipt, two, "100", "2026-12-15")).status());
            var statuses = new java.util.ArrayList<Integer>();
            for (var f : pool.invokeAll(calls)) {
                statuses.add(f.get());
            }
            assertEquals(List.of(200, 422), statuses.stream().sorted().toList());
        }
        assertEquals(d("0"), get("ledger/ar/receipts/" + receipt).number("unallocated"));
    }

    private void foreign() throws Exception {
        customer("U1", "USD", "1110");
        var first = invoice("U1", "100", "2026-12-02", null).text("id"); // at 100
        var note = posted("ledger/ar/credit-notes", note("U1", first, "100", "2026-12-12", "4000", null, null)); // at the invoice's 100, not the day's 110
        assertEquals(List.of("1110 0 10000", "4000 10000 0"), journalLines(note.text("journalId")));
        // Received at 110, used for an invoice at 100: 10 x 10 gained.
        var receipt = posted("ledger/ar/receipts", receiptJson("U1", "50", "2026-12-11", null, null)).text("id");
        var second = invoice("U1", "10", "2026-12-03", null).text("id");
        ok("maker", "POST", "ledger/ar/credits/use", use("Settlement", receipt, second, "10", "2026-12-15"));
        assertEquals(List.of("1110 100 0", "7000 0 100"), journalLines(get("ledger/ar/credits/uses?recordId=" + second).body().get(0).get("journalId").asString()));
        // 40 paid back at 120, received at 110: 400 lost.
        assertEquals(List.of("1010 0 4800", "1110 4400 0", "7000 400 0"),
            journalLines(posted("ledger/ar/refunds", refund("Settlement", receipt, "40", "2026-12-21")).text("journalId")));
    }

    private void suppliers() throws Exception {
        created("ledger/ap/suppliers", "{'code':'S1','name':'Paper Ltd','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':14}");
        var bill = "{'supplierCode':'S1','supplierInvoiceNumber':'%s','billDate':'2026-12-05','description':'Paper','lines':[{'description':'Paper','expenseAccountCode':'5000','quantity':1,'unitPrice':%s,'taxCode':'V16'}]}";
        var other = created("ledger/ap/bills", bill.formatted("P-0", "10")).text("id");
        var id = created("ledger/ap/bills", bill.formatted("P-1", "90")).text("id");
        refused(409, "ledger.bill_duplicate", "maker", "PUT", "ledger/ap/bills/" + id, bill.formatted("P-0", "100"));
        assertEquals(d("116"), ok("maker", "PUT", "ledger/ap/bills/" + id, bill.formatted("P-1", "100")).number("grossTotal")); // its own number is no duplicate
        ok("checker", "POST", "ledger/ap/bills/" + id + "/approve", null);
        ok("checker", "POST", "ledger/ap/bills/" + other + "/reject", null);
        var pay = "{'supplierCode':'S1','paymentDate':'2026-12-06','amount':%s,'bankAccountCode':'1010','allocations':[{'billId':'" + id + "','amount':%s}]}";
        var payment = created("ledger/ap/payments", pay.formatted("50", "50")).text("id");
        ok("maker", "PUT", "ledger/ap/payments/" + payment, pay.formatted("116", "116"));
        ok("checker", "POST", "ledger/ap/payments/" + payment + "/approve", null);
        var note = posted("ledger/ap/debit-notes", note("S1", id, "50", "2026-12-12", "5000", "V16", "CR-77"));
        assertEquals(List.of("DBN-000001", "CR-77", d("58")), List.of(note.text("number"), note.text("partyNumber"), note.number("available")));
        assertEquals(List.of("1300 0 8", "2100 58 0", "5000 0 50"), journalLines(note.text("journalId")));
        var back = posted("ledger/ap/refunds", refund("Note", note.text("id"), "58", "2026-12-15"));
        assertEquals(List.of("1010 58 0", "2100 0 58"), journalLines(back.text("journalId")));
        assertEquals(0, get("ledger/ap/credits?supplier=S1").body().size());
        assertEquals(2, get("ledger/ap/credits/uses?supplier=S1").body().size() + 1); // the bill was paid: only the refund used it

        // Notes are in the tax register, below 0.
        var notes = context.getBean(TaxRegister.class).taxDocuments(LocalDate.of(2026, 12, 12), LocalDate.of(2026, 12, 12)).stream().filter(TaxRegister.TaxDocument::isNote).toList();
        assertEquals(List.of("-50", "-8", "CR-77"), notes.stream().filter(n -> n.number().equals("DBN-000001")).findFirst().map(n -> List.of(
            n.lines().getFirst().net().stripTrailingZeros().toPlainString(), n.lines().getFirst().tax().stripTrailingZeros().toPlainString(), n.partyInvoiceNumber())).orElseThrow());
    }

    /** What Sales does with returned goods: asking twice gives the same note, and it cannot be corrected here. */
    private void otherModules() throws Exception {
        var invoice = invoice("C9", "200", "2026-12-05", null).text("id");
        var command = new TradeNoteBooking.CreditInvoiceCommand("C9", UUID.fromString(invoice), LocalDate.of(2026, 12, 14), "SRT-000001", "Returned",
            List.of(new Receivables.Line("Returned", "4000", d("1"), d("20"), null)), "sales");
        var booking = context.getBean(TradeNoteBooking.class);
        var booked = CurrentUser.runAs("system:sales", () -> booking.creditInvoice(command));
        assertEquals(booked.noteId(), CurrentUser.runAs("system:sales", () -> booking.creditInvoice(command)).noteId());
        refused(422, "ledger.from_other_module", "maker", "PUT", "ledger/ar/credit-notes/" + booked.noteId(), note("C9", null, "1", "2026-12-14", "4000", null, null));
    }

    /** Matched to a statement line of January: at the end of December the entry was still open. */
    private void reconciliationInThePast() throws Exception {
        created("ledger/bank/accounts/KCB/statement-lines", "{'lines':[{'lineDate':'2027-01-02','description':'Charges','amount':-25}]}");
        assertEquals(1, ok("maker", "POST", "ledger/bank/accounts/KCB/auto-match", null).body().get("matched").asInt());
        var december = get("ledger/bank/accounts/KCB/reconciliation?asOf=2026-12-31");
        assertEquals(d("0"), december.number("difference"));
        var open = december.body().get("unmatchedBookLines").valueStream().filter(l -> l.get("matched").asBoolean()).toList();
        assertEquals(List.of("Charges"), open.stream().map(l -> l.get("description").asString()).toList());
        assertTrue(get("ledger/bank/accounts/KCB/reconciliation?asOf=2027-01-31").body().get("unmatchedBookLines").valueStream().noneMatch(l -> l.get("description").asString().equals("Charges")));
    }

    private void journals() throws Exception {
        var newest = get("ledger/journals?take=2").body();
        assertEquals(2, newest.size());
        assertTrue(newest.get(0).get("number").asLong() > newest.get(1).get("number").asLong());
        var refund = get("ledger/journals?search=rfs-000001").body();
        assertEquals(List.of("1", "AP refund RFS-000001 S1", "fin", "checker"), List.of("" + refund.size(), refund.get(0).get("description").asString(),
            refund.get(0).get("sourceModule").asString(), refund.get(0).get("postedBy").asString()));
        assertEquals(0, get("ledger/journals?search=100%25").body().size()); // % is a letter, not "anything"
        assertEquals("checker", get("ledger/journals/" + refund.get(0).get("id").asString()).text("postedBy"));
        assertEquals(0, get("ledger/journals?from=2030-01-01&to=2030-12-31").body().size());
        assertEquals(1, get("ledger/journals?before=2").body().size());
    }
}
