package com.zen36.hr;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.infrastructure.security.SecurityWeb;
import com.zen36.infrastructure.settings.SettingOverrides;
import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.time.format.TextStyle;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.concurrent.Callable;
import java.util.concurrent.Executors;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.junit.jupiter.api.Test;
import org.springframework.mock.web.MockHttpServletResponse;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.request.MockHttpServletRequestBuilder;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/** The .NET story of leave and attendance on the Java backend, as signed-in demo users: asking, approving, balances, and every way of clocking in. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,hr", "zen36.hr.clock-with.pin=true", "zen36.hr.clock-with.biometric=true", "zen36.hr.clock-with.ussd=true"})
class LeaveAttendanceApiTests extends ApiTest {

    private static final String LEAVE = "hr/leave";
    private static final String CLOCK = "hr/clock";
    private static final String TIMES = "hr/attendance";
    private static final String AT_HQ = "'latitude':-1.2865,'longitude':36.8172,'accuracyMeters':20";
    private static final String IN_MOMBASA = "'latitude':-4.0435,'longitude':39.6682,'accuracyMeters':20";

    private final LocalDate today = LocalDate.now(ZoneOffset.ofHours(3));
    private final LocalDate yesterday = today.minusDays(1);
    private MockMvc mvc;
    private String admin;
    private String hr;
    private String cashier;
    private String store;
    private String approver;
    private String viewer;

    private String signIn(String user) throws Exception {
        return "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'" + user + "','password':'123456'}").text("accessToken");
    }

    private Reply link(int status, String code, String signIn) throws Exception { return expect(status, hr, "PUT", CLOCK + "/staff/" + code, "{" + signIn + "}"); }

    private Reply ask(String from, String to, String portion, String startTime) throws Exception {
        return send(cashier, "POST", LEAVE + "/mine", "{'typeCode':'AL','from':'%s','to':'%s','portion':%s,'startTime':%s,'reason':'Family'}".formatted(from, to, portion,
            startTime == null ? "null" : "'" + startTime + "'"));
    }

    private static void is(int status, String code, Reply reply) {
        assertEquals(status, reply.status(), String.valueOf(reply.body()));
        if (code != null) {
            assertEquals(code, reply.code());
        }
    }

    private static BigDecimal annual(Reply year, String what) {
        return year.body().path("balances").valueStream().filter(b -> b.path("typeCode").asString().equals("AL")).findFirst().orElseThrow().path(what).decimalValue().stripTrailingZeros();
    }

    @Test
    void leaveAndEveryWayOfClockingIn() throws Exception {
        mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        context.getBean(DemoUserSeeder.class).seed("123456");
        admin = signIn("admin");
        hr = signIn("hrofficer");
        cashier = signIn("cashier");
        store = signIn("store");
        approver = signIn("approver");
        viewer = signIn("viewer");
        staffAndWeek();
        askingAndDeciding();
        carriedOver();
        clocking();
        var reader = devices();
        dayAndCorrections();
        otherWaysOff(reader);
        cancelledWhileWaiting();
        for (var sql : List.of("UPDATE hr.clock_events SET clocked_at = now()", "DELETE FROM hr.clock_events", "UPDATE hr.leave_requests SET days = 1", "DELETE FROM hr.leave_requests",
            "UPDATE hr.leave_adjustments SET days = 9 WHERE NOT is_carry_over")) {
            assertTrue(sqlRefused(sql), sql);
        }
        assertEquals("0", scalar("SELECT count(*) FROM hr.audit_log WHERE new_values::text ~* 'ScanSecret|KeyHash|\"Hash\"'"));
    }

    private void staffAndWeek() throws Exception {
        for (var who : List.of("E1 Achieng", "E2 Baraka", "E3 Hawa")) {
            expect(201, hr, "POST", "hr/employees", "{'code':'%s','name':'%s','hireDate':'2020-01-06','basicSalary':1000}".formatted((Object[]) who.split(" ")));
        }
        refused(422, "hr.not_linked", cashier, "GET", LEAVE + "/mine?year=2027", null);
        link(404, "E1", "'userName':'nobody','mayWorkRemotely':false");
        link(200, "E1", "'userName':'cashier','phone':'+254712000001','deviceNumber':'7','mayWorkRemotely':false,'pin':'4821'");
        is(409, "hr.taken", link(409, "E2", "'userName':'cashier','mayWorkRemotely':false"));
        link(200, "E2", "'userName':'store','mayWorkRemotely':true");
        link(200, "E3", "'userName':'hrofficer','mayWorkRemotely':false");

        var week = expect(200, cashier, "GET", "hr/work-week", null).body();
        assertEquals("Monday", week.path("days").get(0).path("day").asString());
        expect(403, cashier, "PUT", "hr/work-week", week.toString());
        for (var name : List.of("Jamhuri", "Jamhuri Day (Monday)")) { // renamed: the same date again
            var holidays = expect(200, hr, "PUT", "hr/work-week", "{'days':" + week.path("days") + ",'holidays':[{'date':'2027-12-13','name':'" + name + "','everyYear':false}]}").body().path("holidays");
            assertEquals(1, holidays.size());
            assertEquals(name, holidays.get(0).path("name").asString());
        }
        assertEquals("08:00:00", scalar("SELECT from_time FROM hr.work_days WHERE day = 'Monday'")); // the time on the wall, whatever the server's time zone
        var annual = "{'code':'al','name':'Annual leave','daysPerYear':5,'isPaid':true,'countsAllDays':false,'carryOverDays':2.5}";
        expect(201, hr, "POST", LEAVE + "/types", annual);
        expect(409, hr, "POST", LEAVE + "/types", annual);
        expect(403, viewer, "POST", LEAVE + "/types", annual);
    }

    private void askingAndDeciding() throws Exception {
        // Days are counted without weekend and holiday; parts of one day go together up to the day.
        var days = expect(200, cashier, "GET", LEAVE + "/days?typeCode=AL&from=2027-12-10&to=2027-12-14", null);
        assertEquals(d("2"), days.number("days"));
        assertEquals(1, days.body().path("holidays").size());
        var first = ask("2027-12-10", "2027-12-14", "1", null);
        is(201, null, first);
        is(409, "hr.leave_clash", ask("2027-12-14", "2027-12-14", "0.25", null));
        is(201, null, ask("2027-12-15", "2027-12-15", "0.25", "08:00:00"));
        is(201, null, ask("2027-12-15", "2027-12-15", "0.5", "13:00:00"));
        is(409, "hr.leave_clash", ask("2027-12-15", "2027-12-15", "0.5", null));
        is(422, "hr.leave_not_enough", ask("2027-11-01", "2027-11-03", "1", null)); // 2.25 left
        try (var pool = Executors.newFixedThreadPool(2)) { // at the same moment: only one fits
            var both = pool.invokeAll(List.<Callable<Integer>>of(() -> ask("2027-11-01", "2027-11-02", "1", null).status(), () -> ask("2027-11-08", "2027-11-09", "1", null).status()));
            assertEquals(List.of(201, 422), Stream.of(both.get(0).get(), both.get(1).get()).sorted().toList());
        }

        // Approval: by somebody else, never one's own, also when HR entered it.
        var path = LEAVE + "/requests/" + first.text("id");
        expect(403, cashier, "POST", path + "/approve", "{}");
        expect(404, store, "GET", path, null);
        expect(200, approver, "POST", path + "/approve", "{'remarks':'Enjoy'}");
        link(200, "E2", "'userName':'approver','mayWorkRemotely':true");
        var entered = LEAVE + "/requests/" + expect(201, hr, "POST", LEAVE + "/requests", "{'employeeCode':'E2','typeCode':'AL','from':'2027-03-01','to':'2027-03-01'}").text("id");
        refused(422, "hr.own_leave", approver, "POST", entered + "/approve", "{}");
        link(200, "E2", "'userName':'store','mayWorkRemotely':true");
        expect(200, admin, "POST", entered + "/reject", "{'remarks':'Stock count'}");

        var mine = expect(200, cashier, "GET", LEAVE + "/mine?year=2027", null);
        assertEquals(List.of(d("5"), d("2"), d("2.75"), d("0.25")), Stream.of("entitled", "taken", "waiting", "left").map(w -> annual(mine, w)).toList());
        expect(200, hr, "POST", LEAVE + "/adjustments", "{'employeeCode':'E1','typeCode':'AL','year':2027,'days':1.5,'reason':'Worked on a Sunday'}");
        expect(200, cashier, "POST", path + "/cancel", "{'reason':'Plans changed'}");
        expect(409, cashier, "POST", path + "/cancel", "{}");
        assertEquals(d("3.75"), annual(expect(200, viewer, "GET", LEAVE + "/balances/E1?year=2027", null), "left"));
    }

    /** Twice the same: at most 2.5 days each for three people. */
    private void carriedOver() throws Exception {
        for (var i = 0; i < 2; i++) {
            var carried = expect(200, hr, "POST", LEAVE + "/carry-over/" + (today.getYear() - 1), null);
            assertEquals(List.of(d("3"), d("7.5")), List.of(carried.number("employees"), carried.number("days")));
        }
        assertEquals(d("2.5"), annual(expect(200, hr, "GET", LEAVE + "/balances/E3?year=" + today.getYear(), null), "adjusted"));
    }

    private Reply clock(String who, String direction, String rest) throws Exception { return send(who, "POST", TIMES + "/mine", "{'direction':'" + direction + "'" + rest + "}"); }

    private void clocking() throws Exception {
        // Every day is a working day from here on, whenever the test runs.
        var always = Stream.of(DayOfWeek.values()).map(d -> "{'day':'" + d.getDisplayName(TextStyle.FULL, Locale.ENGLISH) + "','from':'08:00:00','to':'17:00:00'}").collect(Collectors.joining(","));
        expect(200, hr, "PUT", "hr/work-week", "{'days':[" + always + "],'holidays':[]}");
        expect(201, hr, "POST", CLOCK + "/places", "{'code':'HQ','name':'Head office','latitude':-1.2864,'longitude':36.8172,'radiusMeters':100,'scanNeedsLocation':true}");

        // By location: at the office, or anywhere for who may.
        is(400, "hr.location_needed", clock(cashier, "In", ""));
        is(422, "hr.too_far", clock(cashier, "In", "," + IN_MOMBASA));
        is(409, "hr.already_clocked", clock(cashier, "Out", "," + AT_HQ));
        is(201, null, clock(cashier, "In", "," + AT_HQ));
        is(201, null, clock(store, "In", "," + IN_MOMBASA + ",'note':'At the port'"));

        // The code on the screen, only together with the place.
        expect(403, cashier, "GET", CLOCK + "/places/HQ/screen", null);
        var scan = ",'placeCode':'HQ','code':'" + expect(200, hr, "GET", CLOCK + "/places/HQ/screen", null).text("code") + "',";
        is(422, "hr.clock_code_expired", clock(cashier, "Out", ",'placeCode':'HQ','code':'AAAAAAAA'," + AT_HQ));
        is(422, "hr.too_far", clock(cashier, "Out", scan + IN_MOMBASA));
        is(201, null, clock(cashier, "Out", scan + AT_HQ));

        // PIN on the shared tablet.
        var pin = "{'placeCode':'HQ','staffNumber':'7','pin':'%s','direction':'In'}";
        refused(422, "hr.pin_wrong", hr, "POST", CLOCK + "/pin", pin.formatted("0000"));
        assertEquals("1", scalar("SELECT failures FROM hr.clock_pins")); // counted, although the call was refused
        assertEquals("Achieng", expect(201, hr, "POST", CLOCK + "/pin", pin.formatted("4821")).text("employeeName"));
    }

    private MockHttpServletResponse outside(int status, MockHttpServletRequestBuilder call) throws Exception {
        var response = mvc.perform(call).andReturn().getResponse();
        assertEquals(status, response.getStatus(), response.getContentAsString(StandardCharsets.UTF_8));
        return response;
    }

    private String dial(int status, String key, String phone, String text) throws Exception {
        return outside(status, MockMvcRequestBuilders.post("/api/v1/" + CLOCK + "/ussd/USSD?key=" + key).contentType("application/x-www-form-urlencoded").param("sessionId", "1").param("phoneNumber", phone)
            .param("text", text)).getContentAsString(StandardCharsets.UTF_8);
    }

    private JsonNode events(int status, String key) throws Exception {
        var seen = "{'staffNumber':'%s','at':'" + yesterday + "T%s+03:00','externalId':'%s'}";
        var batch = "{'events':[" + String.join(",", seen.formatted("E3", "17:00:00", "3"), seen.formatted("E3", "09:00:00", "1"), seen.formatted("E3", "09:00:20", "2"), seen.formatted("99", "09:00:00", "4"))
            + "]}";
        return JsonMapper.shared().readTree(outside(status, MockMvcRequestBuilders.post("/api/v1/" + CLOCK + "/devices/GATE/events").contentType("application/json").header("X-Device-Key", key)
            .content(batch.replace('\'', '"'))).getContentAsString(StandardCharsets.UTF_8));
    }

    /** Answers with the key of the reader. */
    private String devices() throws Exception {
        // USSD: known by the phone number, the gateway by its key.
        var gateway = expect(201, hr, "POST", CLOCK + "/devices", "{'code':'USSD','name':'USSD','kind':'Ussd'}").text("key");
        var phone = "+254712000001";
        dial(401, "wrong", phone, "");
        assertTrue(dial(200, gateway, phone, "").startsWith("CON Hello Achieng"));
        assertTrue(dial(200, gateway, phone, "2").startsWith("END Clocked out at"));
        assertTrue(dial(200, gateway, phone, "2").startsWith("END You are not clocked in"));
        assertTrue(dial(200, gateway, phone, "3").contains("Annual leave:"));
        assertTrue(dial(200, gateway, "+254799999999", "").startsWith("END This phone number is not registered"));

        // A fingerprint reader: yesterday in, twice the same finger, out; sent again; one it does not know.
        var reader = expect(201, hr, "POST", CLOCK + "/devices", "{'code':'GATE','name':'Gate','kind':'Biometric','placeCode':'HQ'}").text("key");
        events(401, "wrong");
        var sent = events(200, reader);
        assertEquals(List.of(2, 1, 3), List.of(sent.path("accepted").asInt(), sent.path("repeated").asInt(), sent.path("refused").get(0).path("index").asInt()));
        sent = events(200, reader);
        assertEquals(List.of(0, 3), List.of(sent.path("accepted").asInt(), sent.path("repeated").asInt()));
        var renewed = expect(200, hr, "POST", CLOCK + "/devices/GATE/key", null).text("key");
        events(401, reader);
        events(200, renewed);
        return renewed;
    }

    private void statuses(String... wanted) throws Exception {
        assertEquals(List.of(wanted), expect(200, viewer, "GET", TIMES + "/days/" + yesterday, null).body().path("rows").valueStream().map(r -> r.path("day").path("status").asString()).toList());
    }

    /** What the day was, and HR's word on it. */
    private void dayAndCorrections() throws Exception {
        expect(403, cashier, "GET", TIMES + "/days/" + yesterday, null);
        statuses("Absent", "Absent", "Late");
        var one = TIMES + "/days/" + yesterday + "/employees";
        expect(400, hr, "PUT", one + "/E3/mark", "{'mark':'Present'}"); // herself
        expect(200, hr, "PUT", one + "/E2/mark", "{'mark':'Excused','note':'Training'}");
        expect(201, hr, "POST", TIMES + "/employees/E1/events", "{'at':'" + yesterday + "T08:00:00+03:00','direction':'In','note':'Reader was off'}");
        statuses("Present", "Excused", "Late");
        var added = expect(200, viewer, "GET", one + "/E1", null).body().path("events").get(0).path("id").asString();
        expect(200, hr, "POST", TIMES + "/events/" + added + "/void", "{'reason':'Was not there'}");
        expect(200, hr, "PUT", one + "/E2/mark", "{'mark':null}");
        statuses("Absent", "Absent", "Late");

        var where = expect(200, viewer, "GET", TIMES + "/days/" + today + "/employees/E2", null).body().path("events").get(0);
        assertEquals("Remote At the port", where.path("method").asString() + " " + where.path("note").asString());
        assertTrue(Math.abs(where.path("distanceMeters").asInt() - 440_000) < 5_000);
        var row = expect(200, viewer, "GET", TIMES + "/months/" + yesterday.withDayOfMonth(1), null).body().valueStream().filter(r -> r.path("employeeCode").asString().equals("E3")).findFirst().orElseThrow();
        assertEquals(List.of(1, 1, 8), List.of(row.path("present").asInt(), row.path("late").asInt(), row.path("hours").decimalValue().intValueExact()));
        var state = expect(200, store, "GET", TIMES + "/mine?period=" + today.withDayOfMonth(1), null).body();
        assertTrue(state.path("clockedIn").asBoolean());
        assertEquals("[\"Scan\",\"AtPlace\",\"Remote\"]", state.path("methods").toString());
    }

    /** Switched off: refused, whoever asks. */
    private void otherWaysOff(String reader) throws Exception {
        context.getBean(SettingOverrides.class).replace(Map.of("Hr:ClockWith:AtPlace", "false", "Hr:ClockWith:Remote", "false", "Hr:ClockWith:App", "true", "Hr:ClockWith:Biometric", "false"));
        is(201, null, clock(cashier, "In", "," + AT_HQ));
        var kept = expect(200, viewer, "GET", TIMES + "/days/" + today + "/employees/E1", null).body().path("events").valueStream().toList().getLast();
        assertEquals("App", kept.path("method").asString());
        assertTrue(kept.path("latitude").isNull());
        assertEquals("hr.clock_method_off", events(422, reader).path("code").asString());
    }

    private List<String> waiting() throws Exception {
        return expect(200, admin, "GET", "iam/approvals", null).body().valueStream().filter(w -> w.path("recordType").asString().equals("hr.leave_request")).map(w -> w.path("path").asString()).toList();
    }

    /** Nobody has to decide on it any more. */
    private void cancelledWhileWaiting() throws Exception {
        var waiting = waiting();
        var id = waiting.getFirst().substring(waiting.getFirst().lastIndexOf('/') + 1);
        expect(200, hr, "POST", LEAVE + "/requests/" + id + "/cancel", "{'reason':'Plans changed'}");
        assertEquals(waiting.subList(1, waiting.size()), waiting());
    }
}
