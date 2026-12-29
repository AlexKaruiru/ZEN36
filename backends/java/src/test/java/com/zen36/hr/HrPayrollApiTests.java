package com.zen36.hr;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.math.BigDecimal;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;
import tools.jackson.databind.JsonNode;

/** The .NET payroll story on the Java backend, to the same cent, and what .NET's own test leaves out: somebody who leaves, with pay held and paid after clearance. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,tax,hr", "zen36.hr.salaries-expense-account-code=6000", "zen36.hr.net-pay-account-code=2300",
    "zen36.hr.not-returned-account-code=4900"})
class HrPayrollApiTests extends ApiTest {

    private static final String ITEMS = "hr/pay-items";
    private static final String STAFF = "hr/employees";
    private static final String RUNS = "hr/payroll-runs";
    private static final String JANUARY = RUNS + "/preview?period=2027-01-01&payDate=2027-01-28";

    private void payItem(String code, String rule, boolean toAll, int order, String expense, String liability, String rate) throws Exception {
        created(ITEMS, "{'code':'%s','name':'Item %s',%s,'taxable':%s,'appliesToAll':%s,'sequence':%d,'expenseAccountCode':%s,'liabilityAccountCode':%s}".formatted(code, code, rule,
            rule.contains("Earning"), toAll, order, quoted(expense), quoted(liability)));
        if (rate != null) {
            expect(200, "maker", "POST", ITEMS + "/" + code + "/rates", rate);
        }
    }

    private static String quoted(String text) { return text == null ? "null" : "'" + text + "'"; }

    private static String rule(String kind, String method, String basis, boolean beforeTax) {
        return "'kind':'%s','method':'%s','basis':'%s','reducesTaxable':%s".formatted(kind, method, basis, beforeTax);
    }

    private void employee(String code, String name, String hired, String left, String basic) throws Exception {
        created(STAFF, "{'code':'%s','name':'%s','hireDate':'%s','exitDate':%s,'basicSalary':%s}".formatted(code, name, hired, quoted(left), basic));
    }

    private static JsonNode slip(Reply run, String employee) { return run.body().path("payslips").valueStream().filter(p -> p.path("employeeCode").asString().equals(employee)).findFirst().orElseThrow(); }

    private static BigDecimal line(JsonNode slip, String item) {
        return number(slip.path("lines").valueStream().filter(l -> l.path("payItemCode").asString().equals(item)).findFirst().orElseThrow(), "amount");
    }

    private static BigDecimal number(JsonNode node, String field) { return node.path(field).decimalValue().stripTrailingZeros(); }

    private static List<String> texts(JsonNode rows, String field) { return rows.valueStream().map(r -> r.path(field).asString()).toList(); }

    @Test
    void payrollIsRightToTheCentAndPosts() throws Exception {
        accounts("2300 Liability", "2310 Liability", "2320 Liability", "2330 Liability", "6000 Expense", "6010 Expense", "6020 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        setUp();
        var runId = december();
        var january = get(JANUARY);
        assertEquals(d("6000"), line(slip(january, "E1"), "PENS"));
        returns();
        leaver();
        for (var sql : List.of("UPDATE hr.payroll_runs SET net_total = 1 WHERE id = '" + runId + "'", "UPDATE hr.payslips SET net = 1", "UPDATE hr.payslip_lines SET amount = 1",
            "DELETE FROM hr.payroll_runs", "UPDATE hr.pay_item_rates SET rate = 1", "UPDATE hr.employees SET code = 'E9' WHERE code = 'E1'", "DELETE FROM hr.employees WHERE code = 'E3'")) {
            assertTrue(sqlRefused(sql), sql);
        }
        assertFalse(sqlRefused("UPDATE hr.employees SET job_title = 'Senior accountant' WHERE code = 'E1'"));
    }

    private void setUp() throws Exception {
        var five = "{'effectiveFrom':'2026-01-01','rate':5}";
        payItem("HOUSE", rule("Earning", "Fixed", "Basic", false), false, 1, "6010", null, null);
        payItem("PENS", rule("Deduction", "Percent", "Basic", true), true, 1, null, "2310", five);
        payItem("PENSER", rule("EmployerCost", "Percent", "Basic", false), true, 2, "6020", "2310", five);
        payItem("LOAN", rule("Deduction", "Fixed", "Basic", false), false, 3, null, "2330", null);
        payItem("PAYE", rule("Deduction", "Bands", "Taxable", false), true, 1, null, "2320",
            "{'effectiveFrom':'2026-01-01','relief':2400,'bands':[{'from':0,'rate':10},{'from':24000,'rate':25},{'from':32333,'rate':30}]}");
        refused(409, "hr.pay_item_exists", "maker", "POST", ITEMS, "{'code':'paye','name':'Again','kind':'Deduction','method':'Fixed','basis':'Basic','sequence':1,'liabilityAccountCode':'2320'}");
        refused(400, "request.invalid", "maker", "POST", ITEMS, "{'code':'X','name':'No kind','sequence':1}");
        employee("E1", "Achieng Otieno", "2025-03-01", null, "100000");
        expect(200, "maker", "PUT", STAFF + "/E1/pay-items", "{'items':[{'payItemCode':'HOUSE','amount':20000},{'payItemCode':'LOAN','amount':3000}]}");
        employee("E2", "Brian Mwangi", "2026-12-01", null, "30000");
        employee("E3", "Left In November", "2024-01-01", "2026-11-30", "50000");
        refused(409, "hr.employee_exists", "maker", "POST", STAFF, "{'code':'e1','name':'Again','hireDate':'2025-03-01','basicSalary':1}");
    }

    private String december() throws Exception {
        refused(400, "hr.period_invalid", "maker", "POST", RUNS, "{'period':'2026-12-15','payDate':'2026-12-28'}");
        assertEquals(d("112491.65"), get(RUNS + "/preview?period=2026-12-01&payDate=2026-12-28").number("netTotal"));
        var run = created(RUNS, "{'period':'2026-12-01','payDate':'2026-12-28'}");
        assertEquals(List.of("E1", "E2"), texts(run.body().path("payslips"), "employeeCode")); // E3 left before December
        // E1: gross 120,000; pension 5,000 lowers taxable to 115,000; PAYE = 2,400 + 2,083.25 + 24,800.10 - 2,400 relief.
        var e1 = slip(run, "E1");
        assertEquals(List.of(d("120000"), d("115000"), d("5000"), d("34883.35"), d("85116.65")),
            List.of(number(e1, "gross"), number(e1, "taxable"), number(e1, "employerCost"), number(e1, "deductions"), number(e1, "net")));
        assertEquals(List.of(d("26883.35"), d("5000"), d("3000")), List.of(line(e1, "PAYE"), line(e1, "PENS"), line(e1, "LOAN")));
        assertEquals(List.of(d("1125"), d("27375")), List.of(line(slip(run, "E2"), "PAYE"), number(slip(run, "E2"), "net")));
        assertEquals(List.of(d("150000"), d("37508.35"), d("6500"), d("112491.65")), List.of(run.number("grossTotal"), run.number("deductionsTotal"), run.number("employerCostTotal"), run.number("netTotal")));

        var path = RUNS + "/" + run.text("id");
        assertEquals(409, send("maker", "POST", path + "/post", null).status());
        assertEquals(422, send("maker", "POST", path + "/approve", "{'remarks':'mine'}").status());
        var posted = approve("checker", path);
        assertEquals(List.of("2300 0 112491.65", "2310 0 13000", "2320 0 28008.35", "2330 0 3000", "6000 130000 0", "6010 20000 0", "6020 6500 0"), journalLines(posted.text("journalId")));
        assertEquals("2026-12-31", scalar("SELECT entry_date FROM ledger.journal_entries WHERE id = '" + posted.text("journalId") + "'"));
        refused(409, "hr.run_exists", "maker", "POST", RUNS, "{'period':'2026-12-01','payDate':'2026-12-29'}");
        assertEquals("maker", posted.text("changedBy"));
        assertEquals(0, get(RUNS).body().get(0).path("payslips").size());

        var own = get(STAFF + "/E1/payslips").body();
        assertEquals(1, own.size());
        assertEquals(d("85116.65"), number(own.get(0).path("payslip"), "net"));
        assertEquals(0, get(STAFF + "/E3/payslips").body().size());
        assertEquals(7, get("hr/accounts").body().size());
        expect(200, "maker", "PUT", ITEMS + "/LOAN", "{'name':'Loan','sequence':4,'liabilityAccountCode':'2330'}");
        // Pension goes to 6% from January: a new rate version, no code change; December stays as posted.
        expect(200, "maker", "POST", ITEMS + "/PENS/rates", "{'effectiveFrom':'2027-01-01','rate':6}");
        refused(409, "hr.rate_exists", "maker", "POST", ITEMS + "/PENS/rates", "{'effectiveFrom':'2027-01-01','rate':7}");
        return run.text("id");
    }

    /** Older items say which tax they are for, the missing Kenyan ones are added, and Tax starts from what payroll owes. */
    private void returns() throws Exception {
        var accounts = "{'expenseAccountCode':'6020','incomeTaxAccountCode':'2320','pensionAccountCode':'2310','healthAccountCode':'2330','housingLevyAccountCode':'2330','trainingLevyAccountCode':'2330'}";
        refused(409, "hr.pay_item_not_marked", "maker", "POST", ITEMS + "/kenya", accounts);
        expect(200, "maker", "PUT", ITEMS + "/PAYE", "{'name':'Income tax','sequence':1,'liabilityAccountCode':'2320','tax':'IncomeTax'}");
        expect(200, "maker", "PUT", ITEMS + "/PENS", "{'name':'Pension (employee)','sequence':1,'liabilityAccountCode':'2310','tax':'Pension'}");
        expect(200, "maker", "PUT", ITEMS + "/PENSER", "{'name':'Pension (employer)','sequence':2,'expenseAccountCode':'6020','liabilityAccountCode':'2310','tax':'Pension'}");
        assertEquals(4, expect(200, "maker", "POST", ITEMS + "/kenya", accounts).body().size());
        var e1 = slip(get(JANUARY), "E1");
        assertEquals(List.of(d("3300"), d("1800"), d("1800"), d("50")), List.of(line(e1, "SHIF"), line(e1, "AHL"), line(e1, "AHL-ER"), line(e1, "NITA")));

        var numbers = "{'kraPin':'a012345678b','idNumber':'23456789','nssfNumber':'2001234567','shaNumber':'CR123'}";
        expect(200, "maker", "PUT", STAFF + "/E1/tax-numbers", numbers);
        refused(409, "hr.tax_number_taken", "maker", "PUT", STAFF + "/E2/tax-numbers", numbers);
        var returns = get("hr/payroll-returns/2026/12").body();
        assertEquals("2027-01-09", returns.path("dueOn").asString());
        assertEquals(List.of(d("28008.35"), d("13000"), d("0"), d("0"), d("0")), returns.path("totals").valueStream().map(x -> number(x, "total")).toList());
        assertEquals("A012345678B", returns.path("lines").get(0).path("numbers").path("kraPin").asString());
        assertEquals(List.of("WithoutHealth", "WithoutHousingLevy", "WithoutHealth", "WithoutHousingLevy", "NoKraPin", "NoIdNumber", "NoNssfNumber"), texts(returns.path("problems"), "problem"));
        var months = get(STAFF + "/E1/tax-card/2026").body().path("months");
        assertEquals(1, months.size());
        assertEquals(d("26883.35"), number(months.get(0), "incomeTax"));
        expect(200, "maker", "POST", "tax/obligations/kenya-defaults", "{}");
        assertEquals(d("28008.35"), get("tax/returns/PAYE/2026/12/payroll-amount").number("amount"));
    }

    /** Notice in October, pay held from November; a laptop is not given back, so the final pay takes it. */
    private void leaver() throws Exception {
        accounts("4900 Income");
        expect(200, "maker", "PUT", "hr/leaving/setup", "{'checks':[{'area':'IT','name':'Laptop'},{'area':'Security','name':'Badge'}]}");
        employee("E4", "Wanjiru Kamau", "2024-01-01", null, "60000");
        var notice = "{'employeeCode':'E4','reason':'Resigned','noticeOn':'2026-10-15','lastDay':'2026-11-30','holdFrom':'2026-11-01'}";
        var leaving = created("hr/leaving", notice);
        refused(409, "hr.notice_exists", "maker", "POST", "hr/leaving", notice);
        var path = "hr/leaving/" + leaving.text("id");
        assertEquals("[\"Wanjiru Kamau\"]", get(RUNS + "/preview?period=2026-11-01&payDate=2026-11-28").body().path("held").toString());
        refused(409, "hr.leaving_not_ready", "maker", "POST", path + "/clear", null);
        refused(409, "hr.nothing_to_pay", "maker", "POST", path + "/final-pay", "{'payDate':'2026-12-20'}");
        var items = texts(leaving.body().path("items"), "id");
        expect(200, "maker", "PUT", path + "/items/" + items.get(0), "{'state':'Charged','amount':25000,'note':'Lost'}");
        expect(200, "maker", "PUT", path + "/items/" + items.get(1), "{'state':'Done'}");
        assertEquals("[\"2026-11-01\"]", expect(200, "maker", "POST", path + "/clear", null).body().path("toPay").toString());
        var paid = expect(200, "maker", "POST", path + "/final-pay", "{'payDate':'2026-12-20'}").body();
        assertEquals(d("25000"), number(paid, "recovered"));
        assertEquals(0, paid.path("toPay").size());
        var run = approve("checker", RUNS + "/" + paid.path("finalRuns").get(0).path("id").asString());
        assertTrue(journalLines(run.text("journalId")).contains("4900 0 25000"));
        assertEquals("2026-12-20", scalar("SELECT entry_date FROM ledger.journal_entries WHERE id = '" + run.text("journalId") + "'"));
    }
}
