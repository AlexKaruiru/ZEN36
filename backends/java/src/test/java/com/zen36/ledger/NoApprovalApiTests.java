package com.zen36.ledger;

import static org.junit.jupiter.api.Assertions.assertEquals;

import com.zen36.ApiTest;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** A client without maker-checker in finance: documents post at once, except for a "supervised:fin" user and records set back to required. */
@TestPropertySource(properties = {"zen36.approvals.modules.fin.required=false", "zen36.approvals.modules.fin.records.tax_code=true", "zen36.approvals.modules.core.required=false"})
class NoApprovalApiTests extends ApiTest {

    @Test
    void documents_post_at_once_unless_supervised() throws Exception {
        accounts("1010 Asset", "1100 Asset", "2100 Liability", "4000 Income", "5000 Expense");
        expect(201, "maker", "POST", "ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        assertEquals("Pending", expect(201, "maker", "POST", "ledger/tax-codes", "{'code':'ZERO','name':'Zero','rate':0}").text("status"));
        expect(201, "maker", "POST", "ledger/ar/customers", "{'code':'C1','name':'Acme','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':0}");
        expect(201, "maker", "POST", "ledger/ap/suppliers", "{'code':'S1','name':'Supplies','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':0}");
        expect(201, "maker", "POST", "ledger/bank/accounts", "{'code':'BANK1','name':'Main','glAccountCode':'1010'}");

        var invoiceJson = "{'customerCode':'C1','invoiceDate':'2026-12-10','description':'Work','lines':[{'description':'Work','incomeAccountCode':'4000','quantity':1,'unitPrice':500}]}";
        var invoice = expect(201, "maker", "POST", "ledger/ar/invoices", invoiceJson);
        assertEquals("Approved", invoice.text("status"));
        assertEquals("Auto-approved: approval not required by configuration.", invoice.text("verifierRemarks"));
        assertEquals(List.of("1100 500 0", "4000 0 500"), journalLines(invoice.text("journalId")));
        var receipt = expect(201, "maker", "POST", "ledger/ar/receipts", "{'customerCode':'C1','receiptDate':'2026-12-11','amount':500,'bankAccountCode':'1010','allocations':[{'invoiceId':'"
            + invoice.text("id") + "','amount':500}]}");
        assertEquals(List.of("1010 500 0", "1100 0 500"), journalLines(receipt.text("journalId")));
        assertEquals(0, expect(200, "maker", "GET", "ledger/ar/invoices/" + invoice.text("id"), null).number("outstanding").signum());

        var bill = expect(201, "maker", "POST", "ledger/ap/bills", "{'supplierCode':'S1','supplierInvoiceNumber':'9','billDate':'2026-12-10','description':'Paper','lines':"
            + "[{'description':'Paper','expenseAccountCode':'5000','quantity':1,'unitPrice':200}]}");
        var payment = expect(201, "maker", "POST", "ledger/ap/payments", "{'supplierCode':'S1','paymentDate':'2026-12-11','amount':200,'bankAccountCode':'1010','allocations':[{'billId':'"
            + bill.text("id") + "','amount':200}]}");
        assertEquals(List.of("1010 0 200", "2100 200 0"), journalLines(payment.text("journalId")));
        var entry = expect(201, "maker", "POST", "ledger/bank/entries",
            "{'bankAccountCode':'BANK1','kind':'Payment','entryDate':'2026-12-12','amount':5,'counterAccountCode':'5000','description':'Fee'}");
        assertEquals(List.of("1010 0 5", "5000 5 0"), journalLines(entry.text("journalId")));

        // Users and roles are live at once too; "supervised:fin" keeps this one's finance work waiting for a checker.
        expect(201, "maker", "POST", "iam/roles", "{'code':'JUNIOR','name':'Junior','permissions':['fin.ar.edit','supervised:fin']}");
        expect(201, "maker", "POST", "iam/users", "{'userName':'junior','email':'junior@example.test','displayName':'Junior','roleCodes':['JUNIOR'],'initialPassword':'First-pass-2026'}");
        var login = "{'userName':'junior','password':'%s'}";
        var forced = "Bearer " + expect(200, null, "POST", "iam/auth/login", login.formatted("First-pass-2026")).text("accessToken");
        expect(204, forced, "POST", "iam/auth/change-password", "{'currentPassword':'First-pass-2026','newPassword':'Second-pass-2027'}");
        var junior = "Bearer " + expect(200, null, "POST", "iam/auth/login", login.formatted("Second-pass-2027")).text("accessToken");
        var waiting = expect(201, junior, "POST", "ledger/ar/invoices", invoiceJson);
        assertEquals("Pending", waiting.text("status"));
        assertEquals(null, waiting.text("journalId"));
    }
}
