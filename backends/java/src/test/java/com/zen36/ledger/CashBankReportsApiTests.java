package com.zen36.ledger;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.ledger.contracts.BudgetChecks;
import java.time.LocalDate;
import java.util.List;
import org.junit.jupiter.api.Test;

/** The .NET CashBankBudgetApiTests on the Java backend, then the financial statements and year-end close over the same books. */
class CashBankReportsApiTests extends ApiTest {

    private static final String BANK1 = "ledger/bank/accounts/BANK1";

    private static String entry(String kind, String date, String amount, String counter, String to, String reference) {
        return "{'bankAccountCode':'BANK1','kind':'" + kind + "','entryDate':'" + date + "','amount':" + amount + ",'counterAccountCode':" + counter + ",'toBankAccountCode':" + to
            + ",'description':'" + kind + "','reference':'" + reference + "'}";
    }

    private List<String> posted(String entry) throws Exception {
        var id = expect(201, "maker", "POST", "ledger/bank/entries", entry).text("id");
        return journalLines(expect(200, "checker", "POST", "ledger/bank/entries/" + id + "/approve", null).text("journalId"));
    }

    @Test
    void bank_budgets_statements_and_year_end() throws Exception {
        accounts("1010 Asset", "1020 Asset", "3000 Equity", "4100 Income", "6100 Expense", "6200 Expense");
        expect(201, "maker", "POST", "ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        expect(201, "maker", "POST", "ledger/bank/accounts", "{'code':'BANK1','name':'Main','bankName':'KCB','accountNumberLast4':'1234','glAccountCode':'1010'}");
        expect(201, "maker", "POST", "ledger/bank/accounts", "{'code':'BANK2','name':'Savings','bankName':'Equity','accountNumberLast4':'9876','glAccountCode':'1020'}");
        refused(409, "ledger.bank_gl_taken", "maker", "POST", "ledger/bank/accounts", "{'code':'BANK3','name':'Dup','glAccountCode':'1020'}");
        refused(400, "ledger.bank_last4_invalid", "maker", "PUT", BANK1, "{'name':'Main','accountNumberLast4':'12a4'}");
        bank();
        budgets();
        statements();
    }

    private void bank() throws Exception {
        assertEquals(List.of("1010 10000 0", "4100 0 10000"), posted(entry("Receipt", "2026-12-03", "10000", "'4100'", "null", "INT-12")));
        assertEquals(List.of("1010 0 250", "6100 250 0"), posted(entry("Payment", "2026-12-05", "250", "'6100'", "null", "CHG-12")));
        assertEquals(List.of("1010 0 3000", "1020 3000 0"), posted(entry("Transfer", "2026-12-06", "3000", "null", "'BANK2'", "TRF-1")));
        var own = expect(201, "maker", "POST", "ledger/bank/entries", entry("Payment", "2026-12-07", "99", "'6100'", "null", "X")).text("id");
        refused(422, "audit.maker_cannot_check", "maker", "POST", "ledger/bank/entries/" + own + "/approve", null);
        refused(400, "ledger.transfer_same_bank", "maker", "POST", "ledger/bank/entries", entry("Transfer", "2026-12-07", "1", "null", "'BANK1'", "X"));

        expect(201, "maker", "POST", BANK1 + "/statement-lines", "{'lines':[{'lineDate':'2026-12-03','description':'INTEREST','amount':10000},"
            + "{'lineDate':'2026-12-05','description':'FEE','amount':-250},{'lineDate':'2026-12-07','description':'TRANSFER','amount':-3000},"
            + "{'lineDate':'2026-12-08','description':'UNKNOWN','amount':500}]}");
        assertEquals(3, expect(200, "maker", "POST", BANK1 + "/auto-match", null).body().get("matched").asInt());
        reconciles("6750", "7250", "0", "500", "0");
        String fee = null, unknown = null, journalLine = null;
        for (var l : expect(200, "maker", "GET", BANK1 + "/statement-lines", null).body()) {
            if (l.get("description").asString().equals("FEE")) {
                fee = l.get("id").asString();
                journalLine = l.get("matchedJournalLineId").asString();
            } else if (l.get("description").asString().equals("UNKNOWN")) {
                unknown = l.get("id").asString();
            }
        }
        refused(409, "ledger.statement_line_matched", "maker", "DELETE", "ledger/bank/statement-lines/" + fee, null);
        expect(200, "maker", "POST", "ledger/bank/statement-lines/" + fee + "/unmatch", null);
        reconciles("6750", "7250", "-250", "250", "0");
        refused(422, "ledger.match_amount_differs", "maker", "POST", "ledger/bank/statement-lines/" + unknown + "/match", "{'journalLineId':'" + journalLine + "'}");
        expect(200, "maker", "POST", "ledger/bank/statement-lines/" + fee + "/match", "{'journalLineId':'" + journalLine + "'}");
        refused(409, "ledger.journal_line_matched", "maker", "POST", "ledger/bank/statement-lines/" + unknown + "/match", "{'journalLineId':'" + journalLine + "'}");
        expect(204, "maker", "DELETE", "ledger/bank/statement-lines/" + unknown, null);
        reconciles("6750", "6750", "0", "0", "0");

        assertTrue(sqlRefused("UPDATE ledger.bank_entries SET amount = 1 WHERE reference = 'INT-12'"));
        assertTrue(sqlRefused("UPDATE ledger.bank_accounts SET gl_account_code = '1020' WHERE code = 'BANK1'"));
        assertFalse(sqlRefused("UPDATE ledger.bank_accounts SET name = 'Main current' WHERE code = 'BANK1'"));
    }

    private void reconciles(String book, String statement, String openBook, String openStatement, String difference) throws Exception {
        var r = expect(200, "maker", "GET", BANK1 + "/reconciliation?asOf=2026-12-31", null);
        assertEquals(List.of(d(book), d(statement), d(openBook), d(openStatement), d(difference)),
            List.of(r.number("bookBalance"), r.number("statementBalance"), r.number("unmatchedBookTotal"), r.number("unmatchedStatementTotal"), r.number("difference")));
    }

    private void budgets() throws Exception {
        assertEquals(List.of("1010 0 70000", "6200 70000 0"), posted(entry("Payment", "2027-01-10", "70000", "'6200'", "null", "RENT-01")));
        refused(400, "ledger.budget_amounts_invalid", "maker", "POST", "ledger/budgets",
            "{'code':'BAD','name':'Wrong','startMonth':'2027-01-01','months':2,'lines':[{'accountCode':'6200','amounts':[1,2,3]}]}");
        var budget = expect(201, "maker", "POST", "ledger/budgets", "{'code':'FY27','name':'Budget 2027','startMonth':'2027-01-01','months':12,'lines':"
            + "[{'accountCode':'6200','total':720000},{'accountCode':'4100','amounts':[5000,5000,5000,5000,5000,5000,5000,5000,5000,5000,5000,5000]}]}");
        assertEquals(List.of(d("780000"), "2027-12-31"), List.of(budget.number("total"), budget.text("endDate")));
        refused(422, "audit.maker_cannot_check", "maker", "POST", "ledger/budgets/FY27/approve", null);
        expect(200, "checker", "POST", "ledger/budgets/fy27/approve", null);
        var rent = expect(200, "maker", "GET", "ledger/budgets/FY27/vs-actual?from=2027-01-01&to=2027-01-31", null).body().get("rows").get(1);
        assertEquals(List.of("6200", d("60000"), d("70000"), d("116.67")), List.of(rent.get("accountCode").asString(), rent.get("budget").decimalValue().stripTrailingZeros(),
            rent.get("actual").decimalValue().stripTrailingZeros(), rent.get("usedPercent").decimalValue().stripTrailingZeros()));
        assertEquals(d("-10000"), context.getBean(BudgetChecks.class).available("FY27", "6200", LocalDate.of(2027, 1, 1), LocalDate.of(2027, 1, 31)).available().stripTrailingZeros());
        assertEquals("Pending", expect(200, "maker", "PUT", "ledger/budgets/FY27", "{'name':'Budget 2027 (revised)','lines':[{'accountCode':'6200','total':840000}]}").text("status"));
        refused(409, "ledger.budget_code_taken", "maker", "POST", "ledger/budgets",
            "{'code':'fy27','name':'Again','startMonth':'2027-01-01','months':12,'lines':[{'accountCode':'6200','total':1}]}");
        assertTrue(sqlRefused("UPDATE ledger.budgets SET months = 6 WHERE code = 'FY27'"));
    }

    /** 2026: income 10,000, charges 250. The rent of 2027 stays out of the 2026 close. */
    private void statements() throws Exception {
        var tb = expect(200, "maker", "GET", "ledger/reports/trial-balance?to=2026-12-31", null);
        assertEquals(List.of(d("10000"), d("10000")), List.of(tb.number("totalDebit"), tb.number("totalCredit")));
        assertEquals(400, send("maker", "GET", "ledger/reports/profit-and-loss?from=2026-01-01", null).status()); // `to` is required
        refused(400, "ledger.report_range_invalid", "maker", "GET", "ledger/reports/trial-balance?from=2027-01-01&to=2026-12-31", null);

        refused(422, "ledger.year_end_no_period", "maker", "POST", "ledger/year-end-close", "{'yearEnd':'2026-12-31'}");
        expect(201, "maker", "POST", "ledger/periods", "{'code':'2026','startDate':'2026-01-01','endDate':'2026-12-31'}");
        var preview = expect(200, "maker", "GET", "ledger/year-end-close/preview?yearEnd=2026-12-31", null);
        assertEquals(d("9750"), preview.number("netProfit"));
        assertEquals(null, preview.text("journalId"));
        var closed = expect(200, "maker", "POST", "ledger/year-end-close", "{'yearEnd':'2026-12-31'}");
        assertEquals(List.of("3000 0 9750", "4100 10000 0", "6100 0 250"), journalLines(closed.text("journalId")));
        refused(409, "ledger.year_end_nothing_to_close", "maker", "POST", "ledger/year-end-close", "{'yearEnd':'2026-12-31'}");

        assertEquals(d("9750"), expect(200, "maker", "GET", "ledger/reports/profit-and-loss?from=2026-01-01&to=2026-12-31", null).number("netProfit")); // closing left out
        var sheet = expect(200, "maker", "GET", "ledger/reports/balance-sheet?asOf=2026-12-31", null);
        assertEquals(List.of(d("9750"), d("9750"), d("0"), d("0")), List.of(sheet.number("totalAssets"), sheet.number("totalEquity"), sheet.number("currentEarnings"), sheet.number("difference")));
        assertEquals(d("-70000"), expect(200, "maker", "GET", "ledger/reports/balance-sheet?asOf=2027-01-31", null).number("currentEarnings"));

        // Closing the year empties the account, but the budget still shows what was spent.
        expect(201, "maker", "POST", "ledger/periods", "{'code':'2027-12','startDate':'2027-12-01','endDate':'2027-12-31'}");
        expect(200, "maker", "POST", "ledger/year-end-close", "{'yearEnd':'2027-12-31'}");
        var rent = expect(200, "maker", "GET", "ledger/budgets/FY27/vs-actual", null).body().get("rows").valueStream()
            .filter(r -> r.get("accountCode").asString().equals("6200")).findFirst().orElseThrow();
        assertEquals(0, d("70000").compareTo(rent.get("actual").decimalValue()));
    }
}
