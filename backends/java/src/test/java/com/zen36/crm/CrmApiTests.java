package com.zen36.crm;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.infrastructure.notifications.Reminders;
import java.time.Duration;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of a lead that becomes a won deal and of a ticket on the Java backend, and what .NET's own test leaves out: who sees whose opportunities, and reminders. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,crm")
class CrmApiTests extends ApiTest {

    private static final String ACCOUNTS = "crm/accounts";
    private static final String LEADS = "crm/leads";
    private static final String DEALS = "crm/opportunities";
    private static final String ACTIVITIES = "crm/activities";
    private static final String TICKETS = "crm/tickets";

    private Reply post(int status, String path, String json) throws Exception { return expect(status, "maker", "POST", path, json); }

    @Test
    void leadBecomesAWonDealAndATicketRunsItsCourse() throws Exception {
        refused(400, "crm.email_invalid", "maker", "POST", LEADS, "{'fullName':'Jane','email':'jane@lakeside'}");
        var lead = created(LEADS, "{'fullName':'Jane Wambui','company':'Lakeside Hotel','email':'Jane@lakeside.test','phone':'+254700000001','source':'Website','owner':'maker','estimatedValue':500000}");
        assertEquals("jane@lakeside.test", lead.text("email"));
        var leadPath = LEADS + "/" + lead.text("id");
        post(200, leadPath + "/qualify", null);
        var converted = post(200, leadPath + "/convert", "{'opportunityTitle':'Hotel ERP rollout','amount':480000,'currencyCode':'KES','expectedClose':'2027-02-28'}");
        assertEquals("Converted", converted.text("status"));
        var account = converted.text("accountId");
        var contact = converted.text("contactId");
        accountAndContact(account, contact);
        deal(DEALS + "/" + converted.text("opportunityId"), converted.text("opportunityId"));
        refused(422, "crm.lead_closed", "maker", "POST", leadPath + "/disqualify", "{'reason':'too late'}");
        var again = created(LEADS, "{'fullName':'John Otieno','company':'lakeside hotel LTD'}").text("id");
        refused(409, "crm.account_name_taken", "maker", "POST", LEADS + "/" + again + "/convert", "{}");
        assertEquals(account, post(200, LEADS + "/" + again + "/convert", "{'accountId':'" + account + "'}").text("accountId"));

        var ticket = ticket(account, contact);
        for (var sql : List.of("UPDATE crm.leads SET full_name = 'X' WHERE id = '" + lead.text("id") + "'", "UPDATE crm.opportunities SET amount = 1 WHERE id = '" + converted.text("opportunityId") + "'",
            "UPDATE crm.tickets SET subject = 'X' WHERE id = '" + ticket + "'", "UPDATE crm.ticket_comments SET body = 'X'", "DELETE FROM crm.opportunity_stage_changes", "DELETE FROM crm.accounts")) {
            assertTrue(sqlRefused(sql), sql);
        }
        othersDeals(account);
        reminders(account);
    }

    private void accountAndContact(String account, String contact) throws Exception {
        assertEquals("Hospitality", expect(200, "maker", "PUT", ACCOUNTS + "/" + account, "{'name':'Lakeside Hotel Ltd','industry':'Hospitality'}").text("industry"));
        created(ACCOUNTS, "{'name':'Other Ltd'}");
        refused(409, "crm.account_name_taken", "maker", "PUT", ACCOUNTS + "/" + account, "{'name':'OTHER LTD'}");
        refused(409, "crm.account_name_taken", "maker", "POST", ACCOUNTS, "{'name':'other ltd'}");
        assertEquals(1, get(ACCOUNTS + "?search=LAKE").body().size());
        expect(200, "maker", "PUT", "crm/contacts/" + contact, "{'fullName':'Jane W. Wambui','jobTitle':'Owner'}");
        assertEquals(1, get("crm/contacts?accountId=" + account).body().size());
    }

    private void deal(String path, String id) throws Exception {
        var deal = expect(200, "maker", "PUT", path, "{'title':'Hotel ERP','amount':480000,'currencyCode':'kes','owner':'maker'}");
        assertEquals("Lakeside Hotel Ltd 25 KES", deal.text("accountName") + " " + deal.number("probability") + " " + deal.text("currencyCode"));
        post(200, path + "/stage", "{'stage':'Proposal','probability':60,'note':'Sent proposal'}");
        refused(422, "crm.stage_invalid", "maker", "POST", path + "/stage", "{'stage':'Won'}");
        var pipeline = get(DEALS + "/pipeline").body();
        assertEquals(1, pipeline.size());
        assertEquals("Proposal 288000", pipeline.get(0).path("stage").asString() + " " + pipeline.get(0).path("weightedAmount").decimalValue().stripTrailingZeros().toPlainString());
        var won = post(200, path + "/win", "{'note':'Signed'}");
        assertEquals("Won", won.text("stage"));
        assertEquals("Proposal", won.body().path("history").get(0).path("toStage").asString());
        assertEquals(2, get(path).body().path("history").size());
        refused(422, "crm.opportunity_closed", "maker", "POST", path + "/lose", "{'reason':'changed mind'}");

        refused(400, "crm.activity_target_required", "maker", "POST", ACTIVITIES, "{'kind':'Call','subject':'Nobody'}");
        var meeting = created(ACTIVITIES, "{'kind':'Meeting','subject':'Kick-off','dueOn':'2027-01-10','assignedTo':'maker','opportunityId':'" + id + "'}");
        assertEquals("Hotel ERP", meeting.text("about"));
        post(200, ACTIVITIES + "/" + meeting.text("id") + "/complete", "{'outcome':'Plan agreed'}");
        refused(422, "crm.activity_done", "maker", "PUT", ACTIVITIES + "/" + meeting.text("id"), "{'subject':'Again'}");
    }

    private String ticket(String account, String contact) throws Exception {
        var ticket = created(TICKETS, "{'contactId':'" + contact + "','subject':'Cannot print invoices','description':'Printer error','category':'Support','priority':'High'}");
        assertEquals("Lakeside Hotel Ltd, Jane W. Wambui, Open", ticket.text("accountName") + ", " + ticket.text("contactName") + ", " + ticket.text("status"));
        assertEquals(Duration.ofHours(8), Duration.between(OffsetDateTime.parse(ticket.text("openedAt")), OffsetDateTime.parse(ticket.text("dueAt"))));
        var path = TICKETS + "/" + ticket.text("id");
        refused(422, "crm.ticket_status_invalid", "maker", "POST", path + "/close", null);
        post(200, path + "/assign", "{'assignedTo':'support.agent'}");
        post(200, path + "/comments", "{'body':'Driver reinstalled','isInternal':true}");
        post(200, path + "/resolve", "{'resolution':'Driver fixed'}");
        assertEquals("InProgress", post(200, path + "/reopen", "{'reason':'Still failing'}").text("status"));
        post(200, path + "/resolve", "{'resolution':'New toner'}");
        assertEquals("Closed", post(200, path + "/close", null).text("status"));
        refused(422, "crm.ticket_status_invalid", "maker", "POST", path + "/comments", "{'body':'late'}");
        var comments = get(path).body().path("comments");
        assertEquals("[\"Driver reinstalled\",\"Reopened: Still failing\"]", comments.valueStream().map(c -> "\"" + c.path("body").asString() + "\"").toList().toString().replace(", ", ","));
        assertEquals(0, get(TICKETS + "?openOnly=true&accountId=" + account).body().size());
        return ticket.text("id");
    }

    /** Whoever may not see all has only their own, and those without an owner. */
    private void othersDeals(String account) throws Exception {
        context.getBean(DemoUserSeeder.class).seed("123456");
        var sales = "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'sales','password':'123456'}").text("accessToken");
        var deal = "{'accountId':'" + account + "','title':'%s','amount':1000,'currencyCode':'KES','stage':'Prospecting','owner':%s}";
        var others = created(DEALS, deal.formatted("Of the manager", "'salesmanager'")).text("id");
        created(DEALS, deal.formatted("Of nobody", "null"));
        created(DEALS, deal.formatted("Of sales", "'Sales'"));
        created(ACTIVITIES, "{'kind':'Note','subject':'Between us','opportunityId':'" + others + "'}");
        assertEquals("[\"Of sales\",\"Of nobody\"]", expect(200, sales, "GET", DEALS + "?openOnly=true", null).body().valueStream().map(o -> "\"" + o.path("title").asString() + "\"").toList().toString()
            .replace(", ", ","));
        refused(404, "crm.opportunity_not_found", sales, "GET", DEALS + "/" + others, null);
        refused(404, "crm.opportunity_not_found", sales, "POST", DEALS + "/" + others + "/win", "{}");
        assertEquals(0, expect(200, sales, "GET", ACTIVITIES + "?opportunityId=" + others, null).body().size());
        assertEquals(1, get(ACTIVITIES + "?opportunityId=" + others).body().size());
    }

    private void reminders(String account) throws Exception {
        var today = LocalDate.now(ZoneOffset.UTC);
        for (var due : List.of(today, today.plusDays(1), today.minusDays(40))) {
            created(ACTIVITIES, "{'kind':'Call','subject':'Call back','dueOn':'" + due + "','assignedTo':'sales','accountId':'" + account + "'}");
        }
        var found = context.getBeansOfType(Reminders.class).values().stream().flatMap(r -> r.due(today).stream()).filter(r -> r.kind().startsWith("crm.")).toList();
        assertEquals(1, found.size());
        assertEquals("sales", found.getFirst().user());
    }
}
