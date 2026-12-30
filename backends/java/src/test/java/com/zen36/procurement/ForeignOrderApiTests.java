package com.zen36.procurement;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** ForeignOrderApiTests of .NET, same amounts: stock at the rate of each receipt, bills that clear exactly that, the difference as an exchange loss. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,proc", "zen36.procurement.goods-received-not-invoiced-account-code=2150",
    "zen36.ledger.realized-fx-account-code=7000"})
class ForeignOrderApiTests extends ApiTest {

    private static final String LINES = "'lines':[{'lineNo':1,'quantity':%s}]}";

    private List<String> journal(String reference) throws Exception { return journalLines(scalar("SELECT id FROM ledger.journal_entries WHERE reference = '" + reference + "'")); }

    /** Credits and debits of goods received and not billed. */
    private String unbilled() throws Exception {
        return scalar("SELECT trunc(sum(credit)) || ' ' || trunc(sum(debit)) FROM ledger.journal_lines WHERE account_code = '2150'");
    }

    private Reply received(String order, String day, String quantity) throws Exception {
        var receipt = created("proc/goods-receipts", ("{'orderId':'%s','date':'2026-12-%s'," + LINES).formatted(order, day, quantity));
        return approve("checker", "proc/goods-receipts/" + receipt.text("id"));
    }

    private Reply sentBack(String receipt, String invoice, String day, String quantity) throws Exception {
        var back = created("proc/returns", ("{'receiptId':'%s','invoiceId':%s,'date':'2026-12-%s','reason':'Damaged'," + LINES).formatted(receipt, invoice, day, quantity));
        return approve("checker", "proc/returns/" + back.text("id"));
    }

    @Test
    void goods_bought_in_dollars_come_in_at_the_rate_of_the_day_and_the_bills_clear_them() throws Exception {
        tradingSetup();
        accounts("7000 Expense");
        for (var rate : List.of("01 130", "10 132")) {
            var p = rate.split(" ");
            approve("checker", "ledger/exchange-rates/" + created("ledger/exchange-rates", "{'currencyCode':'USD','rateDate':'2026-12-%s','rate':%s}".formatted(p[0], p[1])).text("id"));
        }
        created("ledger/ap/suppliers", "{'code':'USDCO','name':'Dollar Co','currencyCode':'USD','payableAccountCode':'2100','paymentTermsDays':30}");
        var order = created("proc/purchase-orders", "{'supplierCode':'USDCO','orderDate':'2026-11-20','warehouseCode':'MAIN','lines':["
            + "{'itemCode':'PAPER','description':'Paper','quantity':100,'unitPrice':10}]}").text("id");
        approve("checker", "proc/purchase-orders/" + order);

        refused(422, "ledger.rate_missing", "maker", "POST", "proc/goods-receipts", ("{'orderId':'%s','date':'2026-11-25'," + LINES).formatted(order, "60"));
        var first = received(order, "05", "60");
        assertEquals("2026-12-01", first.text("rateDate"));
        assertEquals(0, d("130").compareTo(first.number("exchangeRate")));
        assertEquals(0, d("1300").compareTo(first.body().path("lines").get(0).path("unitCost").decimalValue()));
        assertEquals(List.of("1200 78000 0", "2150 0 78000"), journal(first.text("stockDocumentNumber")));
        received(order, "12", "40");
        assertEquals("130800 0", unbilled());

        // Freight is shared over what the goods cost in shillings.
        var share = expect(200, "maker", "POST", "proc/landed-costs/preview",
            "{'receiptIds':['%s'],'date':'2026-12-12','costs':[{'description':'Freight','amount':600,'basis':'Value'}]}".formatted(first.text("id"))).body().get(0);
        assertEquals(0, d("1310").compareTo(share.path("landedUnitCost").decimalValue()));

        // Ten go back before the bill, five after it.
        sentBack(first.text("id"), "null", "13", "10");
        assertEquals("130800 13000", unbilled());
        var invoice = "";
        for (var number : List.of("D-1", "D-2")) {
            var made = created("proc/supplier-invoices", "{'orderId':'%s','supplierInvoiceNumber':'%s','invoiceDate':'2026-12-14','lines':[{'lineNo':1,'quantity':45,'unitPrice':10}]}".formatted(order, number));
            invoice = made.text("id");
            var bill = approve("checker", "ledger/ap/bills/" + made.text("billId"));
            assertEquals(List.of("2100 0 59400", "2150 58900 0", "7000 500 0"), journal(bill.text("number"))); // 450 dollars at 132
        }
        assertEquals("130800 130800", unbilled());

        var back = sentBack(first.text("id"), "'" + invoice + "'", "15", "5");
        approve("boss", "ledger/ap/debit-notes/" + back.text("debitNoteId")); // the checker made it, by approving the return
        assertEquals(List.of("2100 6600 0", "2150 0 6500", "7000 0 100"), journal(back.text("debitNoteNumber")));
        assertEquals("137300 137300", unbilled());
        assertTrue(sqlRefused("UPDATE proc.goods_receipts SET exchange_rate = 1"));
    }
}
