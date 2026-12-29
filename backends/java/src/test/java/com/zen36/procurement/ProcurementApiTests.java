package com.zen36.procurement;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.ledger.contracts.Payables;
import com.zen36.ledger.contracts.Payables.CreateBillCommand;
import com.zen36.ledger.contracts.Payables.Line;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET stories for buying on the Java backend, same amounts: order, receive in parts, match the invoice, send back, and what is refused. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,proc", "zen36.procurement.goods-received-not-invoiced-account-code=2150"})
class ProcurementApiTests extends ApiTest {

    private static final String ORDERS = "proc/purchase-orders";
    private static final String RECEIPTS = "proc/goods-receipts";
    private static final String RETURNS = "proc/returns";

    private static String order(String supplier, String day, String warehouse, String... lines) {
        return "{'supplierCode':'%s','orderDate':'2026-12-%s','warehouseCode':%s,'reference':'REQ-1','lines':[%s]}".formatted(supplier, day, warehouse == null ? "null" : "'" + warehouse + "'",
            String.join(",", lines));
    }

    private static String stockLine(String item, String quantity, String price) {
        return "{'itemCode':'%s','description':'A4 paper','quantity':%s,'unitPrice':%s,'taxCode':'V16'}".formatted(item, quantity, price);
    }

    private static String serviceLine(String account, String quantity, String price, String tax) {
        return "{'expenseAccountCode':'%s','description':'Office cleaning','quantity':%s,'unitPrice':%s,'taxCode':%s}".formatted(account, quantity, price, tax);
    }

    private static String receipt(String orderId, String day, String... lineAndQuantity) {
        return "{'orderId':'%s','date':'2026-12-%s','lines':[%s]}".formatted(orderId, day, lines(lineAndQuantity));
    }

    /** "1 60": line 1, 60 of it; "1 60 500": at that price. */
    private static String lines(String... specs) {
        var lines = new ArrayList<String>();
        for (var spec : specs) {
            var p = spec.split(" ");
            lines.add("{'lineNo':%s,'quantity':%s%s}".formatted(p[0], p[1], p.length > 2 ? ",'unitPrice':" + p[2] : ""));
        }
        return String.join(",", lines);
    }

    private static String invoice(String orderId, String number, String day, String... lines) {
        return "{'orderId':'%s','supplierInvoiceNumber':'%s','invoiceDate':'2026-12-%s','lines':[%s]}".formatted(orderId, number, day, lines(lines));
    }

    private static String back(String receiptId, String invoiceId, String day, String line) {
        return "{'receiptId':'%s','invoiceId':%s,'date':'2026-12-%s','reason':'Damp','lines':[%s]}".formatted(receiptId, invoiceId == null ? "null" : "'" + invoiceId + "'", day, lines(line));
    }

    private String approvedOrder(String json) throws Exception {
        var id = created(ORDERS, json).text("id");
        approve("checker", ORDERS + "/" + id);
        return id;
    }

    private Reply received(String orderId, String day, String... lines) throws Exception {
        var receipt = approve("checker", RECEIPTS + "/" + created(RECEIPTS, receipt(orderId, day, lines)).text("id"));
        assertNotNull(receipt.text("postedAt"), receipt.body().toString());
        return receipt;
    }

    private Reply billApproved(Reply invoice) throws Exception { return approve("checker", "ledger/ap/bills/" + invoice.text("billId")); }

    /** One field of the order's first line. */
    private String line(String orderId, String field) throws Exception {
        return get(ORDERS + "/" + orderId).body().path("lines").get(0).path(field).decimalValue().stripTrailingZeros().toPlainString();
    }

    @Test
    void buying_from_order_to_return() throws Exception {
        tradingSetup();
        orderChecks();
        var first = inTwoParts();
        services();
        correctingAndClosing();
        refusedByInventory();
        lostSave();
        sendingBack();
        twoAtOnce();
        keptByTheDatabase(first);
    }

    private void orderChecks() throws Exception {
        var choices = get("proc/choices").body();
        assertEquals("KES", choices.path("suppliers").get(0).path("currencyCode").asString());
        for (var list : List.of("items", "warehouses", "accounts", "taxCodes")) {
            assertTrue(choices.path(list).size() > 0, list);
        }
        created("ledger/ap/suppliers", "{'code':'USDCO','name':'Dollar Co','currencyCode':'USD','payableAccountCode':'2100','paymentTermsDays':30}");
        var paper = stockLine("PAPER", "1", "1");
        refused(400, "request.invalid", "maker", "POST", ORDERS, order("S1", "01", "MAIN"));
        refused(404, "proc.supplier_not_found", "maker", "POST", ORDERS, order("NOBODY", "01", "MAIN", paper));
        refused(422, "proc.stock_needs_base_currency", "maker", "POST", ORDERS, order("USDCO", "01", "MAIN", paper));
        refused(400, "proc.warehouse_required", "maker", "POST", ORDERS, order("S1", "01", null, paper));
        refused(404, "proc.warehouse_not_found", "maker", "POST", ORDERS, order("S1", "01", "NONE", paper));
        refused(404, "proc.item_not_found", "maker", "POST", ORDERS, order("S1", "01", "MAIN", stockLine("GHOST", "1", "1")));
        refused(400, "proc.line_invalid", "maker", "POST", ORDERS, order("S1", "01", "MAIN", "{'itemCode':'PAPER','expenseAccountCode':'5200','description':'Both','quantity':1,'unitPrice':1}"));
        refused(400, "proc.line_invalid", "maker", "POST", ORDERS, order("S1", "01", "MAIN", stockLine("PAPER", "1.00001", "1")));
        refused(404, "ledger.tax_code_not_found", "maker", "POST", ORDERS, order("S1", "01", null, serviceLine("5200", "1", "1", "'NOPE'")));
        refused(422, "proc.account_wrong_type", "maker", "POST", ORDERS, order("S1", "01", null, serviceLine("2100", "1", "1", "null"))); // a liability is not an expense
        assertEquals(d("300"), created(ORDERS, order("USDCO", "01", null, serviceLine("5200", "2", "150", "null"))).number("netTotal")); // foreign currency is fine for services
    }

    /** 100 reams at 500, received as 60 and 40, invoiced once. */
    private String inTwoParts() throws Exception {
        var po = created(ORDERS, order("s1", "01", "main", stockLine("paper", "100", "500")));
        var id = po.text("id");
        assertEquals(List.of("50000", "Paper Mills Ltd", "Open", "Pending", "maker"),
            List.of(po.number("netTotal").toPlainString(), po.text("supplierName"), po.text("state"), po.text("status"), po.text("changedBy")));
        assertTrue(po.text("number").startsWith("PO-"));
        refused(422, "proc.order_not_open", "maker", "POST", RECEIPTS, receipt(id, "02", "1 10")); // not approved yet
        refused(422, "audit.maker_cannot_check", "maker", "POST", ORDERS + "/" + id + "/approve", null);
        approve("checker", ORDERS + "/" + id);

        var one = received(id, "04", "1 60");
        assertEquals(List.of("60 worth 30000", "60"), List.of(paper(), line(id, "received")));
        assertTrue(one.text("stockDocumentNumber").startsWith("SR-"));
        refused(422, "proc.over_receipt", "maker", "POST", RECEIPTS, receipt(id, "05", "1 41"));
        refused(400, "proc.lines_required", "maker", "POST", RECEIPTS, receipt(id, "05", "1 1", "1 2"));
        refused(400, "proc.order_line_not_found", "maker", "POST", RECEIPTS, receipt(id, "05", "2 1"));
        var waiting = created(RECEIPTS, receipt(id, "05", "1 40")).text("id");
        refused(409, "proc.receipt_open", "maker", "POST", RECEIPTS, receipt(id, "05", "1 1"));
        approve("checker", RECEIPTS + "/" + waiting);
        balances("1200 50000", "2150 -50000");

        refused(422, "proc.over_invoice", "maker", "POST", "proc/supplier-invoices", invoice(id, "PM-889", "06", "1 101 500"));
        refused(422, "proc.price_mismatch", "maker", "POST", "proc/supplier-invoices", invoice(id, "PM-889", "06", "1 100 510"));
        var si = created("proc/supplier-invoices", invoice(id, "PM-889", "06", "1 100 500"));
        assertEquals(d("58000"), si.number("grossTotal"));
        var bill = billApproved(si);
        assertEquals(List.of("1300 8000 0", "2100 0 58000", "2150 50000 0"), journalLines(bill.text("journalId")));
        refused(422, "proc.over_invoice", "maker", "POST", "proc/supplier-invoices", invoice(id, "PM-890", "06", "1 1 500")); // all of it is invoiced
        assertEquals(List.of("100", "Closed"), List.of(line(id, "invoiced"), get(ORDERS + "/" + id).text("state")));
        assertEquals(2, get(RECEIPTS + "?orderId=" + id).body().size());
        assertEquals(1, get("proc/supplier-invoices?orderId=" + id).body().size());
        assertEquals(1, get(ORDERS + "?supplierCode=s1&state=Closed").body().size());
        return id;
    }

    private void services() throws Exception {
        var id = approvedOrder(order("S1", "01", null, serviceLine("5200", "1", "12000", "null")));
        assertNull(received(id, "31", "1 1").text("stockDocumentNumber")); // no stock moved
        var bill = billApproved(created("proc/supplier-invoices", invoice(id, "CL-12", "31", "1 1 12000")));
        assertTrue(journalLines(bill.text("journalId")).contains("5200 12000 0"));
    }

    private void correctingAndClosing() throws Exception {
        var po = created(ORDERS, order("S1", "07", "MAIN", stockLine("PAPER", "10", "500"), stockLine("PAPER", "5", "500")));
        var path = ORDERS + "/" + po.text("id");
        var fixed = expect(200, "maker", "PUT", path, order("S1", "08", "MAIN", stockLine("PAPER", "4", "510")));
        assertEquals(List.of(po.text("number"), "2040", "1", "Pending"), List.of(fixed.text("number"), fixed.number("netTotal").toPlainString(), "" + fixed.body().path("lines").size(), fixed.text("status")));
        assertEquals("audit.changed_since_seen", expect(409, "checker", "POST", path + "/approve", "{'changedAt':'" + po.text("changedAt") + "'}").code()); // the older version
        approve("checker", path);
        assertTrue(send("maker", "PUT", path, order("S1", "08", "MAIN", stockLine("PAPER", "4", "1"))).status() >= 400); // decided
        assertEquals("Cancelled", expect(200, "maker", "POST", path + "/cancel", null).text("state"));
        refused(422, "proc.order_not_open", "maker", "POST", RECEIPTS, receipt(po.text("id"), "09", "1 1"));

        var early = approvedOrder(order("S1", "08", null, serviceLine("5200", "10", "100", "null")));
        received(early, "09", "1 4");
        refused(422, "proc.order_has_receipts", "maker", "POST", ORDERS + "/" + early + "/cancel", null);
        assertEquals("Closed", expect(200, "maker", "POST", ORDERS + "/" + early + "/close", null).text("state"));
        refused(422, "proc.order_not_open", "maker", "POST", RECEIPTS, receipt(early, "09", "1 1"));
        created("proc/supplier-invoices", invoice(early, "CL-13", "09", "1 4 100")); // what came is still invoiced
        assertEquals("Rejected", expect(200, "checker", "POST", ORDERS + "/" + created(ORDERS, order("S1", "08", null, serviceLine("5200", "1", "1", "null"))).text("id") + "/reject",
            "{'remarks':'Not needed'}").text("status"));
    }

    /** The period is closed: the reason is kept, nothing moved, and posting again works once it is open. */
    private void refusedByInventory() throws Exception {
        var id = approvedOrder(order("S1", "10", "MAIN", stockLine("PAPER", "3", "500"), serviceLine("5200", "1", "200", "null")));
        var waiting = RECEIPTS + "/" + created(RECEIPTS, receipt(id, "10", "2 1", "1 3")).text("id");
        var period = "ledger/periods/" + created("ledger/periods", "{'code':'2026-12-10','startDate':'2026-12-10','endDate':'2026-12-10'}").text("id");
        expect(200, "checker", "POST", period + "/close", null);
        var refused = approve("checker", waiting);
        assertEquals("Approved", refused.text("status"));
        assertNull(refused.text("postedAt"));
        assertNotNull(refused.text("postingError"));
        assertEquals("0", line(id, "received"));
        refused(422, "proc.posting_failed", "checker", "POST", waiting + "/post", null);
        refused(409, "proc.receipt_open", "maker", "POST", RECEIPTS, receipt(id, "10", "1 1"));
        expect(200, "checker", "POST", period + "/reopen", null);
        var done = expect(200, "checker", "POST", waiting + "/post", null);
        assertNotNull(done.text("postedAt"));
        assertNull(done.text("postingError"));
        assertEquals(List.of("3", "103 worth 51500"), List.of(line(id, "received"), paper()));
        assertEquals("1", scalar("SELECT COUNT(*) FROM inv.stock_documents WHERE source_key = 'proc:grn:" + waiting.substring(RECEIPTS.length() + 1).replace("-", "") + "'"));
        refused(409, "proc.not_postable", "checker", "POST", waiting + "/post", null);
        billApproved(created("proc/supplier-invoices", invoice(id, "PM-895", "11", "1 3 500", "2 1 200")));
    }

    /** A bill that payables has but our lost save does not is taken over; somebody else's bill with that number is refused. */
    private void lostSave() throws Exception {
        var id = approvedOrder(order("S1", "11", null, serviceLine("5200", "2", "50", "null")));
        received(id, "11", "1 2");
        var next = "PI-%06d".formatted(Integer.parseInt(scalar("SELECT last_number FROM proc.document_counters WHERE series = 'PI'")) + 1);
        leaveBill("X-1", "PI-999999");
        leaveBill("X-2", next);
        refused(409, "proc.bill_duplicate", "maker", "POST", "proc/supplier-invoices", invoice(id, "X-1", "11", "1 1 50"));
        var linked = created("proc/supplier-invoices", invoice(id, "X-2", "11", "1 1 50"));
        assertEquals(next, linked.text("number"));
        assertEquals("1", scalar("SELECT COUNT(*) FROM ledger.ap_bills WHERE supplier_invoice_number = 'X-2'"));
        assertEquals(linked.text("billNumber"), scalar("SELECT number FROM ledger.ap_bills WHERE supplier_invoice_number = 'X-2'"));
    }

    private void leaveBill(String number, String reference) throws Exception {
        CurrentUser.runAs("maker", () -> context.getBean(OwnTransaction.class).run(() -> context.getBean(Payables.class).createBill(new CreateBillCommand("S1", number,
            LocalDate.of(2026, 12, 11), reference, "Left behind", List.of(new Line("Cleaning", "5200", BigDecimal.ONE, new BigDecimal(50), null)), "proc"))));
    }

    /** 32 reams at 600 on top of 103 at 500; 2 go back before they are invoiced, 2 after. They leave at the average cost. */
    private void sendingBack() throws Exception {
        var before = List.of(balance("2150"), balance("2100"), balance("1300"), balance("5900"));
        var id = approvedOrder(order("S1", "18", "MAIN", stockLine("PAPER", "32", "600")));
        var grn = created(RECEIPTS, receipt(id, "18", "1 32")).text("id");
        refused(422, "proc.not_received", "maker", "POST", RETURNS, back(grn, null, "19", "1 1"));
        approve("checker", RECEIPTS + "/" + grn);
        assertEquals("135 worth 70700", paper());
        var pi = created("proc/supplier-invoices", invoice(id, "PM-900", "19", "1 30 600"));
        refused(422, "proc.return_needs_invoice", "maker", "POST", RETURNS, back(grn, null, "19", "1 3"));
        refused(400, "proc.return_too_early", "maker", "POST", RETURNS, back(grn, null, "17", "1 1"));
        var out = approve("checker", RETURNS + "/" + created(RETURNS, back(grn, null, "19", "1 2")).text("id"));
        assertTrue(out.text("stockDocumentNumber").startsWith("SI-"));
        assertEquals("133 worth 69652.59", paper()); // 2 x 523.7037
        assertEquals(List.of("Closed", "2"), List.of(get(ORDERS + "/" + id).text("state"), line(id, "returned")));

        refused(422, "proc.over_return", "maker", "POST", RETURNS, back(grn, pi.text("id"), "19", "1 31"));
        var path = RETURNS + "/" + created(RETURNS, back(grn, pi.text("id"), "19", "1 2")).text("id");
        refused(409, "proc.return_open", "maker", "POST", RETURNS, back(grn, pi.text("id"), "19", "1 1"));
        refused(422, "audit.maker_cannot_check", "maker", "POST", path + "/approve", null);
        assertTrue(approve("checker", path).text("postingError").contains("BILL-")); // finance has not approved the bill
        assertEquals("133 worth 69652.59", paper());
        refused(422, "proc.return_posting_failed", "checker", "POST", path + "/post", null);
        billApproved(pi);
        out = expect(200, "checker", "POST", path + "/post", null);
        assertEquals("131 worth 68605.18", paper());
        assertTrue(out.text("debitNoteNumber").startsWith("DBN-"));
        approve("finance", "ledger/ap/debit-notes/" + out.text("debitNoteId"));
        // 30 x 600 + 16% less 2 x 600 + 16%; the difference between 600 and the average cost, 4 times, went to stock adjustments
        balances("2150 " + before.get(0).toPlainString(), "2100 " + before.get(1).subtract(d("19488")).toPlainString(), "1300 " + before.get(2).add(d("2688")).toPlainString(),
            "5900 " + before.get(3).subtract(d("305.18")).toPlainString());
        assertEquals(2, get(RETURNS + "?orderId=" + id).body().size());
    }

    /** The last 10 of an order asked for twice at the same moment: one receipt, not two. */
    private void twoAtOnce() throws Exception {
        var id = approvedOrder(order("S1", "20", null, serviceLine("5200", "10", "10", "null")));
        try (var threads = Executors.newFixedThreadPool(4)) {
            var tasks = new ArrayList<Callable<Integer>>();
            for (var i = 0; i < 4; i++) {
                tasks.add(() -> send("maker", "POST", RECEIPTS, receipt(id, "20", "1 10")).status());
            }
            var answers = new ArrayList<Integer>();
            for (var f : threads.invokeAll(tasks)) {
                answers.add(f.get());
            }
            assertEquals(List.of(201, 409, 409, 409), answers.stream().sorted().toList());
        }
    }

    private void keptByTheDatabase(String orderId) throws Exception {
        for (var sql : List.of("UPDATE proc.purchase_orders SET supplier_code = 'S2'", "UPDATE proc.purchase_order_lines SET unit_price = 1", "UPDATE proc.purchase_order_lines SET received = 0",
            "UPDATE proc.purchase_order_lines SET returned = 0 WHERE returned > 0", "DELETE FROM proc.goods_receipts", "UPDATE proc.supplier_invoice_lines SET quantity = 1",
            "UPDATE proc.purchase_returns SET reason = 'x'", "UPDATE proc.purchase_return_lines SET quantity = 1", "DELETE FROM proc.purchase_returns")) {
            assertTrue(sqlRefused(sql), sql);
        }
        assertEquals("Created", scalar("SELECT action FROM proc.audit_log WHERE entity_type = 'PurchaseOrder' AND entity_id = '" + orderId + "' ORDER BY changed_at LIMIT 1"));
        // Stock is worth what its ledger account says.
        assertEquals(balance("1200"), d(scalar("SELECT SUM(value) FROM inv.stock_balances")));
        var settings = get("iam/settings").body().path("settings").toString();
        for (var key : List.of("Procurement:GoodsReceivedNotInvoicedAccountCode", "Approvals:Modules:proc:Records:purchase_order", "Approvals:Modules:proc:Records:goods_receipt",
            "Approvals:Modules:proc:Records:return")) {
            assertTrue(settings.contains(key), key);
        }
        assertTrue(context.getBean(ApprovalPolicy.class).isRequired("proc.return"));
    }
}
