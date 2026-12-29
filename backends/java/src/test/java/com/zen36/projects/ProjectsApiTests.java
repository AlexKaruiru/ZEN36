package com.zen36.projects;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.projects.contracts.ProjectCosting;
import com.zen36.sharedkernel.BusinessTime;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of time and costs billed and a milestone invoiced on the Java backend, and what .NET's own test leaves out: rates hidden from the team, costs from other modules, closing. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,prj")
class ProjectsApiTests extends ApiTest {

    private static final String PROJECTS = "prj/projects";
    private static final String ONE = PROJECTS + "/PRJ1";
    private static final String TWO = PROJECTS + "/PRJ2";
    private static final LocalDate TODAY = BusinessTime.today();

    private Reply post(String path, String json) throws Exception { return expect(200, "maker", "POST", path, json); }

    private static String project(String code, String billing, int value) {
        return "{'code':'" + code + "','name':'Road survey " + code + "','manager':'maker','billing':'" + billing + "','startDate':'" + TODAY.minusDays(20)
            + "','customerCode':'c1','contractValue':" + value + ",'incomeAccountCode':'4700'}";
    }

    private static String hours(String person, String hours) {
        return "{'projectCode':'prj1','taskCode':'survey','date':'" + TODAY.minusDays(5) + "','hours':" + hours + ",'description':'Site walk'" + (person == null ? "" : ",'person':'" + person + "'") + "}";
    }

    private long waiting(String who) throws Exception {
        return expect(200, who, "GET", "iam/approvals", null).body().valueStream().filter(w -> w.path("recordType").asString().equals("prj.time")).count();
    }

    @Test
    void timeAndCostsAreBilledAndAMilestoneInvoiced() throws Exception {
        accounts("1100 Asset", "4700 Income", "5000 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        created("ledger/ar/customers", "{'code':'C1','name':'Ministry of Works','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':30}");
        refused(400, "prj.invalid", "maker", "POST", PROJECTS, project("PR J1", "TimeAndMaterials", 0));
        refused(422, "prj.income_account", "maker", "POST", PROJECTS, project("PRJ1", "TimeAndMaterials", 0).replace("4700", "5000"));
        assertEquals("Ministry of Works", created(PROJECTS, project("prj1", "TimeAndMaterials", 0)).text("customerName"));
        refused(409, "prj.exists", "maker", "POST", PROJECTS, project("PRJ1", "NonBillable", 0));
        post(ONE + "/tasks", "{'code':'SURVEY','name':'Field survey','budgetHours':40,'budgetCost':50000}");
        refused(409, "prj.exists", "maker", "POST", ONE + "/tasks", "{'code':'survey','name':'Again'}");
        expect(200, "maker", "PUT", ONE + "/members", "{'userName':'maker','costRate':1000,'billRate':2000,'role':'Surveyor'}");
        assertEquals(1, expect(200, "maker", "PUT", ONE + "/members", "{'userName':'Maker','costRate':1000,'billRate':2500,'role':'Surveyor'}").body().path("members").size());

        var time = time();
        costs();
        var project = get(ONE);
        assertEquals(List.of(d("8"), d("18000"), d("31000")), List.of(project.number("hours"), project.number("cost"), project.number("unbilled")));
        choices();
        bill();
        milestone();
        assertEquals("[31000, 100000]", get("prj/billing").body().valueStream().map(b -> b.path("billed").decimalValue().stripTrailingZeros().toPlainString()).toList().toString());
        closing();
        for (var sql : List.of("UPDATE prj.time_entries SET hours = 1 WHERE id = '" + time + "'", "DELETE FROM prj.time_entries WHERE id = '" + time + "'", "UPDATE prj.costs SET amount = 1",
            "UPDATE prj.milestones SET amount = 1 WHERE status = 3", "DELETE FROM prj.invoices", "UPDATE prj.projects SET code = 'PRJ9' WHERE code = 'PRJ1'")) {
            assertTrue(sqlRefused(sql), sql);
        }
    }

    /** Eight hours approved by someone else; the team sees no rates. */
    private String time() throws Exception {
        var id = created("prj/time", hours(null, "8")).text("id");
        refused(422, "prj.not_member", "maker", "POST", "prj/time", hours("outsider", "2"));
        refused(422, "prj.day_full", "maker", "POST", "prj/time", hours(null, "16.25"));
        refused(400, "prj.invalid", "maker", "POST", "prj/time", hours(null, "0.3"));
        post("prj/time/" + id + "/submit", null);
        assertEquals("1 for the checker, 0 for the maker", waiting("checker") + " for the checker, " + waiting("maker") + " for the maker");
        refused(403, "prj.same_person", "maker", "POST", "prj/time/" + id + "/approve", null);
        expect(200, "checker", "POST", "prj/time/" + id + "/reject", "{'reason':'Which site?'}");
        post("prj/time/" + id + "/submit", null);
        assertNull(expect(200, "checker", "POST", "prj/time/" + id + "/approve", null).text("rejectReason"));
        refused(422, "prj.time_state", "maker", "DELETE", "prj/time/" + id, null);

        context.getBean(DemoUserSeeder.class).seed("123456");
        var member = "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'member','password':'123456'}").text("accessToken");
        expect(200, "maker", "PUT", ONE + "/members", "{'userName':'member','costRate':500,'billRate':1500}");
        var draft = expect(201, member, "POST", "prj/time", hours(null, "1.5"));
        assertNull(draft.text("cost"));
        assertNotNull(get("prj/time?from=" + TODAY.minusDays(9) + "&to=" + TODAY + "&person=member").body().get(0).path("cost").numberValue());
        assertEquals(1, expect(200, member, "GET", "prj/time?from=" + TODAY.minusDays(9) + "&to=" + TODAY, null).body().size());
        assertEquals("[\"member\"]", expect(200, member, "GET", "prj/time/projects", null).body().get(0).path("people").toString());
        refused(403, "prj.not_allowed", member, "POST", "prj/time", hours("maker", "1"));
        expect(204, member, "DELETE", "prj/time/" + draft.text("id"), null);
        return id;
    }

    /** One typed in; one sent twice by another module counts once and is not deleted here. */
    private void costs() throws Exception {
        var cost = "{'taskCode':'SURVEY','date':'" + TODAY.minusDays(4) + "','type':'Material','description':'Survey pegs','amount':10000,'markupPercent':10}";
        created(ONE + "/costs", cost);
        expect(204, "maker", "DELETE", ONE + "/costs/" + created(ONE + "/costs", cost).text("id"), null);
        expect(200, "maker", "PUT", ONE + "/tasks/survey", "{'name':'Field survey','budgetHours':40,'budgetCost':50000,'closed':true}");
        refused(422, "prj.task_closed", "maker", "POST", ONE + "/costs", cost);
        expect(200, "maker", "PUT", ONE + "/tasks/survey", "{'name':'Field survey','budgetHours':40,'budgetCost':50000}");
        created(PROJECTS, project("PRJ3", "NonBillable", 0));
        post(PROJECTS + "/PRJ3/tasks", "{'code':'T1','name':'Own work'}");
        var costing = context.getBean(ProjectCosting.class);
        var sent = new ProjectCosting.Cost("PRJ3", "t1", TODAY, "Material", "Cement", new BigDecimal("250.50"), true, "Inventory", "inv.issue:1:1");
        for (var i = 0; i < 2; i++) {
            CurrentUser.runAs("store", () -> {
                costing.recordCost(sent);
                return null;
            });
        }
        var costs = get(PROJECTS + "/PRJ3/costs").body();
        assertEquals("1 Inventory false", costs.size() + " " + costs.get(0).path("source").asString() + " " + costs.get(0).path("billable").asBoolean());
        refused(422, "prj.cost_locked", "maker", "DELETE", PROJECTS + "/PRJ3/costs/" + costs.get(0).path("id").asString(), null);
        assertThrows(DomainException.class, () -> costing.recordCost(new ProjectCosting.Cost("PRJ3", "T1", TODAY, "Material", "Cement", BigDecimal.ONE, true, "Manual", "x")));
    }

    private void choices() throws Exception {
        var choices = get("prj/choices").body();
        assertEquals("4700 Ministry of Works", choices.path("incomeAccounts").get(0).path("code").asString() + " " + choices.path("customers").get(0).path("name").asString());
        assertEquals(1, choices.path("incomeAccounts").size());
    }

    private void bill() throws Exception {
        var preview = get("prj/billing/PRJ1?upTo=" + TODAY);
        assertEquals("31000 in 2", preview.number("total").toPlainString() + " in " + preview.body().path("lines").size());
        var body = "{'upTo':'" + TODAY + "'}";
        assertEquals(d("31000"), post(ONE + "/bill", body).number("amount"));
        assertEquals(d("31000"), get("ledger/ar/invoices?customer=C1").body().get(0).path("grossTotal").decimalValue().stripTrailingZeros());
        refused(422, "prj.nothing_to_bill", "maker", "POST", ONE + "/bill", body);
        refused(422, "prj.invoiced", "maker", "PUT", ONE, project("PRJ1", "NonBillable", 0));

        // Finance rejects it: the hours and costs are billed again under a new reference.
        refused(422, "prj.invoice_not_rejected", "maker", "POST", ONE + "/invoices/1/free", null);
        refused(404, "prj.not_found", "maker", "POST", ONE + "/invoices/9/free", null);
        assertTrue(sqlRefused("UPDATE prj.time_entries SET invoice_number = NULL WHERE invoice_number IS NOT NULL"));
        reject(ONE);
        assertEquals("true true", flags(ONE));
        post(ONE + "/invoices/1/free", null);
        assertEquals("true false", flags(ONE));
        refused(422, "prj.invoice_not_rejected", "maker", "POST", ONE + "/invoices/1/free", null);
        assertEquals("0 31000", get(ONE).number("billed").toPlainString() + " " + get(ONE).number("unbilled").toPlainString());
        var again = post(ONE + "/bill", body);
        assertEquals("PRJ-PRJ1-2 31000", again.text("reference") + " " + again.number("amount").toPlainString());
    }

    private void reject(String project) throws Exception {
        expect(200, "checker", "POST", "ledger/ar/invoices/" + get(project + "/invoices").body().get(0).path("invoiceId").asString() + "/reject", "{'remarks':'Wrong rate'}");
    }

    private String flags(String project) throws Exception {
        var first = get(project + "/invoices").body().get(0);
        return first.path("rejected").asBoolean() + " " + first.path("canFree").asBoolean();
    }

    private void milestone() throws Exception {
        created(PROJECTS, project("PRJ2", "FixedPrice", 300000));
        var due = "'dueDate':'" + TODAY.plusDays(3) + "'";
        var id = post(TWO + "/milestones", "{'name':'Concept approved'," + due + ",'amount':100000}").body().path("milestones").get(0).path("id").asString();
        refused(422, "prj.over_contract", "maker", "POST", TWO + "/milestones", "{'name':'Rest'," + due + ",'amount':200000.01}");
        refused(422, "prj.milestone_state", "maker", "POST", TWO + "/milestones/" + id + "/invoice", null);
        expect(200, "maker", "PUT", TWO + "/milestones/" + id, "{'name':'Concept agreed'," + due + ",'amount':100000}");
        var reminders = context.getBeansOfType(Reminders.class).values().stream().flatMap(r -> r.due(TODAY).stream()).filter(r -> r.kind().equals("prj.milestone")).toList();
        assertEquals("[Concept agreed]", reminders.stream().map(Reminders.Reminder::name).toList().toString());
        post(TWO + "/milestones/" + id + "/reach", null);
        post(TWO + "/milestones/" + id + "/invoice", null);
        reject(TWO);
        post(TWO + "/invoices/1/free", null);
        assertEquals("Reached", get(TWO).body().path("milestones").get(0).path("status").asString());
        post(TWO + "/milestones/" + id + "/invoice", null);
        assertEquals(d("100000"), get(TWO).number("billed"));
        assertNotNull(get(TWO + "/invoices").body().get(0).path("invoiceId").stringValue());
    }

    private void closing() throws Exception {
        var last = post(TWO + "/milestones", "{'name':'Handed over','dueDate':'" + TODAY + "','amount':5000}").body().path("milestones").get(1).path("id").asString();
        post(TWO + "/milestones/" + last + "/reach", null);
        refused(422, "prj.status", "maker", "POST", TWO + "/status?status=Active", null);
        post(TWO + "/status?status=Completed", null);
        refused(422, "prj.unbilled", "maker", "POST", TWO + "/status?status=Closed", null);
        post(TWO + "/milestones/" + last + "/invoice", null);
        refused(422, "prj.invoice_not_posted", "maker", "POST", TWO + "/status?status=Closed", null);
        for (var i : get(TWO + "/invoices").body()) {
            if (!i.path("rejected").asBoolean()) {
                approve("checker", "ledger/ar/invoices/" + i.path("invoiceId").asString());
            }
        }
        assertEquals("Closed", post(TWO + "/status?status=Closed", null).text("status"));
        refused(422, "prj.not_active", "maker", "POST", TWO + "/tasks", "{'code':'LATE','name':'Late'}");
    }
}
