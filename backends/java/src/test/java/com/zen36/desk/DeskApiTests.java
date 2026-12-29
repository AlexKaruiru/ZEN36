package com.zen36.desk;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.desk.application.DeskDeadlines;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.identity.application.NotificationDispatcher;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.security.SecurityWeb;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.mock.web.MockHttpServletResponse;
import org.springframework.mock.web.MockMultipartFile;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;

/** The .NET story of a staff ticket on the Java backend, as signed-in demo users: who sees and may do what, lateness, news, files and ranking. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,desk")
class DeskApiTests extends ApiTest {

    private static final String TICKETS = "desk/tickets";
    private static final int TOO_LARGE = 50 * 1024 * 1024 + 1;

    @TempDir
    static Path folder;

    private String hr;
    private String maker;
    private String helper;
    private String other;
    private String boss;
    private String it;
    private final Map<String, String> stageIds = new HashMap<>();

    @DynamicPropertySource
    static void store(DynamicPropertyRegistry registry) { registry.add("zen36.desk.storage-path", folder::toString); }

    private String signIn(String user) throws Exception {
        return "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'" + user + "','password':'123456'}").text("accessToken");
    }

    private void run(Runnable step) {
        CurrentUser.runAs(DeskDeadlines.ACTOR, () -> {
            step.run();
            return null;
        });
    }

    private void deadlines() { run(context.getBean(DeskDeadlines.class)::run); }

    private void tell() { run(context.getBean(NotificationDispatcher.class)::tellChanges); }

    private static void sql(String text) throws Exception { assertTrue(!sqlRefused(text), text); }

    private List<String> news(String who) throws Exception {
        return expect(200, who, "GET", "iam/notifications", null).body().valueStream().filter(n -> n.path("category").asString().equals("Tickets")).map(n -> n.path("kind").asString()).sorted().toList();
    }

    private Reply move(int status, String who, String url, String stage, String text) throws Exception {
        return expect(status, who, "POST", url + "/move", "{'stageId':'" + stageIds.get(stage) + "','text':" + (text == null ? "null" : "'" + text + "'") + "}");
    }

    private static List<String> all(Reply reply, String list, String field) {
        return (list == null ? reply.body() : reply.body().path(list)).valueStream().map(x -> x.path(field).asString()).toList();
    }

    private MockHttpServletResponse send(String who, String path, byte[] content, String name, String commentId) throws Exception {
        var mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        if (content == null) {
            return mvc.perform(MockMvcRequestBuilders.get("/api/v1/" + path).header("Authorization", who)).andReturn().getResponse();
        }
        var request = MockMvcRequestBuilders.multipart("/api/v1/" + path).file(new MockMultipartFile("file", name, "image/png", content));
        if (commentId != null) {
            request.param("commentId", commentId);
        }
        return mvc.perform(request.header("Authorization", who)).andReturn().getResponse();
    }

    @Test
    void ticketFromTheFirstWordToTheRanking() throws Exception {
        context.getBean(DemoUserSeeder.class).seed("123456");
        tell(); // the first run only notes the time
        hr = signIn("hrofficer");
        maker = signIn("accountant");
        helper = signIn("store");
        other = signIn("cashier");
        boss = signIn("manager");
        setup();
        stages();
        var one = passedOn();
        wordsAndFiles(one);
        late(one);
        solvedAndClosed(one);
        nobodyHasIt();
        ranking();
    }

    private void setup() throws Exception {
        var category = "{'name':'IT','escalateTo':'manager'}";
        expect(403, maker, "GET", "desk/categories", null);
        expect(400, hr, "POST", "desk/categories", category.replace("manager", "nobody"));
        it = expect(201, hr, "POST", "desk/categories", category).text("id");
        expect(409, hr, "POST", "desk/categories", category);
        expect(400, hr, "PUT", "desk/severities/High", "{'meaning':'One person cannot work','answerHours':9,'resolveHours':3}");
        expect(200, hr, "PUT", "desk/severities/High", "{'meaning':'One person cannot work','answerHours':3,'resolveHours':9}");
        var hours = expect(200, hr, "GET", "desk/working-hours", null);
        var monday = hours.body().path("days").path(0);
        assertEquals("UTC+03:00 Monday 08:00:00", hours.text("timeZone") + " " + monday.path("day").asString() + " " + monday.path("from").asString());
        var days = hours.body().path("days").toString();
        for (var name : List.of("Jamhuri Day", "Independence Day")) { // renamed: the same date again
            hours = expect(200, hr, "PUT", "desk/working-hours", "{'days':" + days + ",'closedDays':[{'date':'2027-12-12','name':'" + name + "'}]}");
            assertEquals(List.of(name), all(hours, "closedDays", "name"));
        }
        expect(400, hr, "PUT", "desk/working-hours", "{'days':[],'closedDays':[]}");
    }

    /** The client's own names and order. */
    private void stages() throws Exception {
        var path = "desk/stages";
        var stages = new ArrayList<String>();
        expect(200, hr, "GET", path, null).body().forEach(s -> stages.add(s.toString()));
        assertEquals(8, stages.size());
        expect(403, maker, "PUT", path, stages.toString());
        expect(400, hr, "PUT", path, stages.toString().replace("true", "false"));
        expect(400, hr, "PUT", path, stages.subList(1, 8).toString());
        var short1 = new ArrayList<>(stages);
        short1.remove(6);
        expect(409, hr, "PUT", path, short1.toString()); // one is missing
        var changed = new ArrayList<>(stages);
        changed.set(6, stages.get(6).replaceAll("\"kind\":\"\\w+\"", "\"kind\":\"Closed\""));
        expect(400, hr, "PUT", path, changed.toString());
        changed.set(6, stages.get(6).replaceAll("\"name\":\"[^\"]+\"", "\"name\":\"Quality check\""));
        changed.add("{'name':'Waiting for parts','kind':'InProgress'}");
        var saved = expect(200, hr, "PUT", path, changed.toString());
        assertEquals(List.of("New", "Assigned", "In progress", "Reopened", "Resolved", "Support testing", "Quality check", "Closed", "Waiting for parts"), all(saved, null, "name"));
        saved.body().forEach(s -> stageIds.put(s.path("name").asString(), s.path("id").asString()));
    }

    private String ticket(String title, String to) {
        return "{'title':'" + title + "','categoryId':'" + it + "','severity':'High','assignedTo':" + (to == null ? "null" : "'" + to + "'") + "}";
    }

    /** Made for someone, passed on, seen by those on it only. */
    private String passedOn() throws Exception {
        expect(400, maker, "POST", TICKETS, ticket(" ", null));
        expect(400, maker, "POST", TICKETS, ticket("For nobody we know", "ghost"));
        var made = expect(201, maker, "POST", TICKETS, ticket("Printer is broken", "Store"));
        assertTrue(made.body().path("can").path("edit").asBoolean());
        assertEquals("store Assigned Open", made.text("assignedTo") + " " + made.text("stage") + " " + made.text("status"));
        var one = TICKETS + "/" + made.text("id");
        expect(404, other, "GET", one, null);
        assertEquals(0, expect(200, other, "GET", TICKETS, null).body().size());
        expect(403, helper, "PUT", one, ticket("Mine now", null));
        assertEquals(List.of("Created", "Edited"), all(expect(200, maker, "PUT", one, ticket("The printer is broken", null)), "events", "kind"));
        move(403, maker, one, "In progress", null);
        expect(200, helper, "POST", one + "/assign", "{'assignedTo':'cashier','note':'She has the key'}");
        expect(200, helper, "GET", one, null); // had it: still sees it
        move(200, other, one, "In progress", null);
        move(200, other, one, "Waiting for parts", "Ordered today");
        return one;
    }

    private void wordsAndFiles(String one) throws Exception {
        var comment = expect(201, other, "POST", one + "/comments", "{'text':'Looking at it'}").text("id");
        var picture = "picture".getBytes(StandardCharsets.UTF_8);
        assertEquals(400, send(other, one + "/files", picture, "run.exe", comment).getStatus());
        assertEquals(400, send(maker, one + "/files", picture, "not-my-comment.png", comment).getStatus());
        var large = send(other, one + "/files", new byte[TOO_LARGE], "long.mp4", null);
        assertTrue(large.getStatus() == 400 && large.getContentAsString().contains("The file is larger than 50 MB."), large.getContentAsString());
        var added = send(other, one + "/files", picture, "jam.png", comment);
        assertEquals(201, added.getStatus(), added.getContentAsString());
        assertEquals(1, kept()); // the refused ones left nothing behind
        var file = one + "/files/" + scalar("SELECT id FROM desk.ticket_files");
        assertEquals("picture", send(maker, file, null, null, null).getContentAsString());
        var download = send(hr, file, null, null, null); // sees all
        assertTrue(download.getHeader("Content-Disposition").startsWith("attachment") && download.getHeader("Content-Disposition").contains("jam.png"));
        assertEquals("image/png", download.getContentType());
        expect(403, maker, "DELETE", file, null);
        expect(204, other, "DELETE", file, null);
        expect(404, maker, "GET", file, null);
        assertEquals(0, kept());
    }

    private static long kept() throws Exception {
        try (var files = Files.walk(folder)) {
            return files.filter(Files::isRegularFile).count();
        }
    }

    /** Noted once, and the category's person hears. */
    private void late(String one) throws Exception {
        sql("UPDATE desk.tickets SET due_at = now() - interval '1 minute'");
        deadlines();
        deadlines();
        var t = expect(200, boss, "GET", one, null);
        assertTrue(t.body().path("late").asBoolean() && t.body().path("escalated").asBoolean());
        assertEquals(List.of("Created", "Edited", "Assigned", "Started", "Moved", "Commented", "FileAdded", "FileRemoved", "Escalated"), all(t, "events", "kind"));
    }

    private void solvedAndClosed(String one) throws Exception {
        move(400, other, one, "Resolved", null);
        move(200, other, one, "Resolved", "Paper removed");
        var t = move(200, other, one, "Quality check", null);
        assertEquals("Testing Quality check", t.text("status") + " " + t.text("stage"));
        sql("UPDATE desk.tickets SET stage_since = now() - interval '30 days'");
        deadlines(); // what is being tested does not close by itself
        expect(200, other, "POST", one + "/assign", "{'assignedTo':'store'}");
        move(403, helper, one, "Closed", null);
        move(400, helper, one, "Reopened", null);
        assertEquals("cashier", move(200, helper, one, "Reopened", "Jams again").text("assignedTo")); // back to who solved it
        move(200, other, one, "Resolved", "New roller");
        assertTrue(all(expect(200, maker, "GET", one, null), "moves", "name").contains("Closed"));
        sql("UPDATE desk.tickets SET stage_since = now() - interval '8 days'");
        deadlines();
        t = expect(200, maker, "GET", one, null);
        assertEquals("Closed 0", t.text("stage") + " " + t.body().path("moves").size()); // by itself
        move(422, maker, one, "Reopened", "Again");
        expect(422, maker, "POST", one + "/comments", "{'text':'Thanks'}");
        refused(422, "desk.status", maker, "DELETE", one, null);
    }

    /** The category's person hears at once. A deleted one is gone, its history is not. */
    private void nobodyHasIt() throws Exception {
        var second = expect(201, maker, "POST", TICKETS, ticket("Wrong", null));
        sql("UPDATE desk.tickets SET answer_by = now() - interval '1 minute' WHERE number = '" + second.text("number") + "'");
        deadlines();
        deadlines();
        tell();
        tell();
        assertEquals(List.of("ticket.comment", "ticket.resolved", "ticket.resolved"), news(maker));
        assertEquals(List.of("ticket.assigned", "ticket.assigned"), news(helper));
        assertEquals(List.of("ticket.assigned", "ticket.escalated", "ticket.reopened"), news(other));
        assertEquals(List.of("ticket.answer_late", "ticket.escalated", "ticket.unassigned"), news(boss));
        var gone = TICKETS + "/" + second.text("id");
        refused(422, "audit.not_owner", boss, "DELETE", gone, null);
        expect(204, maker, "DELETE", gone, null);
        expect(404, maker, "GET", gone, null);
        assertEquals("3", scalar("SELECT count(*) FROM desk.ticket_events WHERE ticket_id = '" + second.text("id") + "'"));
        assertTrue(sqlRefused("DELETE FROM desk.ticket_events"));
        assertEquals(0, expect(200, maker, "GET", TICKETS, null).body().size());
        assertEquals(1, expect(200, maker, "GET", TICKETS + "?withClosed=true", null).body().size());
    }

    private void ranking() throws Exception {
        var today = LocalDate.now(ZoneOffset.UTC);
        var span = "desk/performance?from=" + today.minusDays(2) + "&to=" + today.plusDays(2);
        expect(403, maker, "GET", span, null);
        expect(400, hr, "GET", "desk/performance", null);
        expect(400, hr, "GET", "desk/performance?from=9999-12-30&to=9999-12-31", null);
        var rows = expect(200, hr, "GET", span, null).body();
        var row = rows.path(0);
        assertEquals("1: 1 cashier 1 1 0 1", rows.size() + ": " + row.path("rank").asInt() + " " + row.path("person").asString() + " " + row.path("solved").asInt() + " " + row.path("late").asInt() + " "
            + row.path("onTimePercent").asInt() + " " + row.path("reopened").asInt());
    }
}
