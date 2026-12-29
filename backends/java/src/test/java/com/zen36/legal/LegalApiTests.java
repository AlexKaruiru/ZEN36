package com.zen36.legal;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.sharedkernel.BusinessTime;
import java.time.LocalDate;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of a contract, a case, an obligation and a lawyer's fee on the Java backend, and what .NET's own test leaves out: reminders, bad terms, who sees which fees. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,legal", "zen36.legal.fees-expense-account-code=6300"})
class LegalApiTests extends ApiTest {

    private static final String CONTRACTS = "legal/contracts";
    private static final LocalDate TODAY = BusinessTime.today();
    private static final LocalDate END = TODAY.plusDays(100);

    private Reply post(String path, String json) throws Exception { return expect(200, "maker", "POST", path, json); }

    private static String terms(LocalDate start, LocalDate end, String more) {
        return "{'title':'Office lease','counterparty':'Lakeview Properties','startDate':'" + start + "','endDate':" + (end == null ? "null" : "'" + end + "'") + ",'noticeDays':90" + more + "}";
    }

    private static final String RENEWS = ",'autoRenew':true,'renewalTermMonths':12";

    private List<String> due(String who, String query) throws Exception {
        return expect(200, who, "GET", "legal/reminders" + query, null).body().valueStream().map(r -> r.path("kind").asString() + " " + r.path("overdue").asString() + " " + r.path("detail").asString()).toList();
    }

    @Test
    void contractsCasesObligationsAndFees() throws Exception {
        accounts("2100 Liability", "6300 Expense", "4000 Income");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        created("ledger/ap/suppliers", "{'code':'ADV1','name':'Advocates LLP','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':30}");
        var contract = contract();
        legalCase(contract);
        obligation();
        assertTrue(sqlRefused("UPDATE legal.contracts SET start_date = '2020-01-01'"));
        assertTrue(sqlRefused("UPDATE legal.contracts SET title = 'X'"));
        assertTrue(sqlRefused("UPDATE legal.cases SET outcome = 'Won'"));
        assertTrue(sqlRefused("UPDATE legal.contract_renewals SET note = 'X'"));
        assertTrue(sqlRefused("UPDATE legal.legal_fees SET amount = 1"));
        assertTrue(sqlRefused("DELETE FROM legal.obligation_completions"));
        assertTrue(sqlRefused("DELETE FROM legal.contracts"));
    }

    private String contract() throws Exception {
        refused(400, "legal.dates_invalid", "maker", "POST", CONTRACTS, terms(TODAY, TODAY.minusDays(1), ",'autoRenew':false"));
        refused(400, "legal.contract_terms_invalid", "maker", "POST", CONTRACTS, terms(TODAY, null, RENEWS));
        refused(400, "legal.contract_terms_invalid", "maker", "POST", CONTRACTS, terms(TODAY, END, ",'autoRenew':false,'value':10"));
        var made = created(CONTRACTS, terms(TODAY.minusYears(1), END, RENEWS + ",'contractType':'Lease','owner':'maker','value':1200000,'currencyCode':'kes'"));
        assertEquals("LC-000001 PendingApproval KES " + END.minusDays(90), made.text("number") + " " + made.text("state") + " " + made.text("currencyCode") + " " + made.text("noticeDate"));
        var path = CONTRACTS + "/" + made.text("id");
        assertEquals(1, expect(200, "checker", "GET", "iam/approvals", null).body().size());
        assertEquals(422, reply("maker", path + "/approve"));
        // Waiting: every date may be corrected, also to an earlier one; whoever does may not approve.
        expect(200, "checker", "PUT", path, terms(TODAY.minusDays(300), END.minusDays(20), RENEWS));
        assertEquals(422, reply("checker", path + "/approve"));
        assertEquals("maker", expect(200, "maker", "PUT", path, terms(TODAY.minusYears(1), END, RENEWS)).text("createdBy"));
        refused(422, "legal.contract_not_active", "maker", "POST", path + "/renew", "{}");
        expect(200, "checker", "POST", path + "/approve", "{'remarks':'ok'}");
        refused(422, "legal.contract_decided", "maker", "PUT", path, terms(TODAY, END, RENEWS));

        var choices = expect(200, "maker", "GET", "legal/choices", null).body();
        assertEquals("ADV1 6300 KES 1", choices.path("suppliers").path(0).path("code").asString() + " " + choices.path("feesAccountCode").asString() + " " + choices.path("currencyCode").asString() + " "
            + choices.path("expenseAccounts").size());
        assertEquals(List.of("ContractNotice false Renews automatically on " + END.format(java.time.format.DateTimeFormatter.ofPattern("dd MMM yyyy", java.util.Locale.ENGLISH)) + " unless notice is given"), due("maker", ""));
        assertEquals(List.of(), due("maker", "?days=5"));
        assertTrue(due("maker", "?asOf=" + END.plusDays(1)).getFirst().endsWith("renews by itself: record the renewal"));

        assertEquals(END.plusMonths(12).toString(), post(path + "/renew", "{'note':'Another year'}").text("endDate"));
        refused(422, "legal.renewal_invalid", "maker", "POST", path + "/renew", "{'newEndDate':'" + END + "','note':'Shorter'}");
        refused(400, "legal.text_invalid", "maker", "POST", path + "/terminate", "{'terminatedOn':'" + END + "','reason':''}");
        var ended = post(path + "/terminate", "{'terminatedOn':'" + END + "','reason':'Moved office'}");
        assertEquals("Terminated 1", ended.text("state") + " " + ended.body().path("renewals").size());
        assertEquals(List.of(), due("maker", "?days=366"));
        return made.text("id");
    }

    private int reply(String who, String path) throws Exception { return expect(422, who, "POST", path, "{'remarks':'mine'}").status(); }

    private void legalCase(String contract) throws Exception {
        var details = "{'title':'Supplier dispute','caseType':'Commercial','forum':'High Court','courtReference':'HCCC 12/2026','opposingParty':'Acme','ourRole':'Defendant','counsel':'Advocates LLP','exposure':2000000,"
            + "'openedOn':'" + TODAY.minusDays(60) + "'}";
        refused(400, "legal.amount_invalid", "maker", "POST", "legal/cases", details.replace("2000000", "-1"));
        var id = created("legal/cases", details).text("id");
        var path = "legal/cases/" + id;
        refused(400, "legal.dates_invalid", "maker", "POST", path + "/events", "{'eventDate':'" + TODAY + "','description':'Mention','nextActionOn':'" + TODAY.minusDays(1) + "'}");
        post(path + "/events", "{'eventDate':'" + TODAY.minusDays(9) + "','description':'Mention','nextActionOn':'" + TODAY.minusDays(1) + "','nextAction':'Hearing'}");
        assertEquals(List.of("CaseAction true Hearing"), due("maker", ""));

        var fee = "{'caseId':'" + id + "','supplierCode':'adv1','supplierInvoiceNumber':'ADV-77','invoiceDate':'" + TODAY.minusDays(20) + "','description':'Defence fees','amount':150000}";
        refused(400, "legal.fee_target_required", "maker", "POST", "legal/fees", fee.replace("'caseId':'" + id + "',", ""));
        refused(422, "legal.account_invalid", "maker", "POST", "legal/fees", fee.replace("'amount'", "'expenseAccountCode':'4000','amount'"));
        refused(404, "legal.supplier_not_found", "maker", "POST", "legal/fees", fee.replace("adv1", "none"));
        var booked = created("legal/fees", fee);
        assertEquals("FEE-000001 6300", booked.text("number") + " " + booked.text("expenseAccountCode"));
        var bill = get("ledger/ap/bills/" + booked.text("billId"));
        assertEquals("ADV-77 FEE-000001", bill.text("supplierInvoiceNumber") + " " + bill.text("reference"));
        assertEquals(d("150000"), bill.number("grossTotal"));
        refused(409, "legal.fee_duplicate", "maker", "POST", "legal/fees", fee);
        assertEquals(d("150000"), get(path).number("feesTotal"));
        created("legal/fees", fee.replace("'caseId':'" + id, "'contractId':'" + contract).replace("ADV-77", "ADV-78"));
        assertEquals(2, get("legal/fees").body().size());
        assertEquals(1, get("legal/fees?contractId=" + contract).body().size());

        post(path + "/close", "{'closedOn':'" + TODAY + "','outcome':'Settled'}");
        refused(422, "legal.case_closed", "maker", "POST", path + "/events", "{'eventDate':'" + TODAY + "','description':'After close'}");
        assertEquals("0 1", get("legal/cases?openOnly=true").body().size() + " " + get("legal/cases").body().size());
    }

    private void obligation() throws Exception {
        var due = TODAY.minusDays(2);
        var body = "{'title':'File VAT return','authority':'KRA','owner':'maker','frequency':'Monthly','firstDueDate':'" + due + "'}";
        var monthly = created("legal/obligations", body);
        var once = created("legal/obligations", body.replace("Monthly", "OneOff"));
        assertEquals(List.of("Obligation true KRA", "Obligation true KRA"), due("maker", ""));
        assertEquals(2, context.getBeansOfType(Reminders.class).values().stream().flatMap(r -> r.due(TODAY).stream()).filter(r -> r.kind().equals("legal.obligation")).count());
        var done = post("legal/obligations/" + monthly.text("id") + "/complete", "{'completedOn':'" + TODAY + "','evidenceReference':'ACK-1122'}");
        assertEquals(due.plusMonths(1).toString(), done.text("nextDueDate"));
        assertTrue(done.body().path("completions").path(0).path("late").asBoolean());
        var path = "legal/obligations/" + once.text("id");
        post(path + "/complete", "{'completedOn':'" + due + "'}");
        refused(422, "legal.obligation_done", "maker", "POST", path + "/complete", "{'completedOn':'" + due + "'}");

        context.getBean(DemoUserSeeder.class).seed("123456");
        var officer = "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'legal','password':'123456'}").text("accessToken");
        assertEquals(2, expect(200, officer, "GET", "legal/fees", null).body().size());
        assertEquals(1, due(officer, "?days=60").size());
    }
}
