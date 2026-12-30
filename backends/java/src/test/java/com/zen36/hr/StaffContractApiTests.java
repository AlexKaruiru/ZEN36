package com.zen36.hr;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.notifications.Reminders;
import com.zen36.infrastructure.security.SecurityWeb;
import java.nio.charset.StandardCharsets;
import java.nio.file.Path;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.mock.web.MockHttpServletResponse;
import org.springframework.mock.web.MockMultipartFile;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import tools.jackson.databind.json.JsonMapper;

/** The .NET story on the Java backend: contracts, renewal and probation; suspension on part of the pay; sign-in closed meanwhile and after leaving; coming back. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,hr", "zen36.hr.salaries-expense-account-code=6000", "zen36.hr.net-pay-account-code=2300"})
class StaffContractApiTests extends ApiTest {

    private static final String CONTRACTS = "hr/contracts";
    private static final String SUSPENSIONS = "hr/suspensions";
    private static final String BAD = "hr.invalid";

    @TempDir
    static Path folder;

    @DynamicPropertySource
    static void store(DynamicPropertyRegistry registry) { registry.add("zen36.hr.storage-path", folder::toString); }

    private static String contract(String kind, String from, String to, String probation) {
        return "{'employeeCode':'E1','kind':'%s','startsOn':'%s','endsOn':%s,'probationEndsOn':%s}".formatted(kind, from, quoted(to), quoted(probation));
    }

    private static String quoted(String text) { return text == null ? "null" : "'" + text + "'"; }

    private static String suspend(String who, String from, int percent, boolean close, String reason) {
        return "{'employeeCode':'%s','fromDate':'%s','expectedUntil':'2026-12-04','payPercent':%d,'closeSignIn':%s,'reason':'%s'}".formatted(who, from, percent, close, reason);
    }

    private List<String> reminders(String today) {
        return context.getBeansOfType(Reminders.class).values().stream().flatMap(r -> r.due(LocalDate.parse(today)).stream()).filter(r -> r.kind().startsWith("hr."))
            .map(r -> r.kind() + " " + r.number() + " " + r.due()).toList();
    }

    private List<String> texts(String path, String list, String field) throws Exception { return get(path).body().path(list).valueStream().map(r -> r.path(field).asString()).toList(); }

    private Reply login(int status) throws Exception { return expect(status, null, "POST", "iam/auth/login", "{'userName':'boss','password':'Root-pass-2026x'}"); }

    @Test
    void contractsSuspensionAndComingBack() throws Exception {
        accounts("2300 Liability", "6000 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        for (var code : List.of("E1", "E2", "E3")) {
            created("hr/employees", "{'code':'%s','name':'Person %s','hireDate':'2025-01-01','basicSalary':21000}".formatted(code, code));
        }
        contracts();
        papers();
        suspension();
        signIn();
        for (var sql : List.of("UPDATE hr.staff_contracts SET note = 'x' WHERE cancelled_at IS NOT NULL", "DELETE FROM hr.staff_contracts", "UPDATE hr.suspensions SET pay_percent = 100",
            "DELETE FROM hr.suspensions", "UPDATE hr.employees SET previous_code = NULL", "UPDATE hr.contract_files SET file_name = 'other.pdf'")) {
            assertTrue(sqlRefused(sql), sql);
        }
    }

    private void contracts() throws Exception {
        refused(400, BAD, "maker", "POST", CONTRACTS, contract("Permanent", "2025-01-01", "2026-12-31", null));
        refused(400, BAD, "maker", "POST", CONTRACTS, contract("FixedTerm", "2025-01-01", null, null));
        refused(400, BAD, "maker", "POST", CONTRACTS, contract("FixedTerm", "2025-01-01", "2026-12-31", "2026-01-01")); // more than twelve months
        refused(400, BAD, "maker", "POST", CONTRACTS, contract("FixedTerm", "2024-12-31", "2026-12-31", null)); // before they came
        var first = created(CONTRACTS, contract("FixedTerm", "2025-01-01", "2030-12-31", "2025-06-30"));
        assertEquals(List.of("CON-000001", "Running", "true"), List.of(first.text("number"), first.text("state"), first.text("isLatest")));
        assertEquals(List.of("E2", "E3"), texts(CONTRACTS, "without", "employeeCode"));

        var path = CONTRACTS + "/" + first.text("id");
        assertEquals(List.of("hr.probation CON-000001 2025-06-30"), reminders("2025-06-01"));
        refused(400, BAD, "maker", "POST", path + "/confirm", "{'confirmedOn':'2024-06-30'}");
        expect(200, "maker", "POST", path + "/confirm", "{'confirmedOn':'2025-06-30'}");
        refused(409, "hr.contract_confirmed", "maker", "POST", path + "/confirm", "{'confirmedOn':'2025-06-30'}");
        assertEquals(List.of(), reminders("2025-06-01"));
        assertEquals(List.of("hr.contract CON-000001 2030-12-31"), reminders("2030-12-01"));

        // The next contract takes over from its first day; the one before is history, until the next is cancelled.
        refused(400, BAD, "maker", "POST", CONTRACTS, contract("Permanent", "2025-01-01", null, null));
        var second = created(CONTRACTS, contract("Permanent", "2026-07-01", null, null));
        assertEquals(List.of("CON-000002", "CON-000001"), texts(CONTRACTS + "?employee=e1", "contracts", "number"));
        assertEquals(List.of("Running", "Replaced"), texts(CONTRACTS, "contracts", "state"));
        assertEquals("2026-06-30", texts(CONTRACTS, "contracts", "lastDay").get(1));
        assertEquals(List.of(), reminders("2030-12-01"));
        refused(409, "hr.contract_closed", "maker", "PUT", path, contract("FixedTerm", "2025-01-01", "2030-12-31", "2025-06-30"));
        expect(200, "maker", "POST", CONTRACTS + "/" + second.text("id") + "/cancel", "{'reason':'Wrong person'}");
        assertEquals(List.of("Cancelled", "Running"), texts(CONTRACTS, "contracts", "state"));

        // An ended contract does not end the work by itself: HR sees who works on without one.
        var ended = expect(200, "maker", "PUT", path, contract("FixedTerm", "2025-01-01", "2025-12-31", "2025-06-30"));
        assertEquals(List.of("Ended", "true"), List.of(ended.text("state"), ended.text("stillHere")));
    }

    private MockHttpServletResponse paper(String who, String path, String fileName, String name, String content) throws Exception {
        var request = MockMvcRequestBuilders.multipart("/api/v1/" + path).file(new MockMultipartFile("file", fileName, "application/pdf", content.getBytes(StandardCharsets.UTF_8)));
        if (name != null) {
            request.param("name", name);
        }
        var mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        return mvc.perform(request.header(who.startsWith("Bearer ") ? "Authorization" : "X-Dev-User", who)).andReturn().getResponse();
    }

    private String kept(String path, String fileName, String name) throws Exception {
        var reply = paper("maker", path, fileName, name, "stamped");
        assertEquals(201, reply.getStatus(), reply.getContentAsString());
        return JsonMapper.shared().readTree(reply.getContentAsString()).path("id").asString();
    }

    /** The company's form is uploaded once; the signed copy is kept with its contract. */
    private void papers() throws Exception {
        var templates = "hr/contract-templates";
        var signed = CONTRACTS + "/" + get(CONTRACTS + "?employee=E1").body().path("contracts").get(1).path("id").asString() + "/files";
        assertEquals(400, paper("maker", templates, "form.docx", null, "x").getStatus()); // no name
        assertEquals(400, paper("maker", templates, "form.html", "Form", "x").getStatus());
        assertEquals(400, paper("maker", signed, "empty.pdf", null, "").getStatus());
        assertEquals(404, paper("maker", CONTRACTS + "/" + UUID.randomUUID() + "/files", "signed.pdf", null, "x").getStatus());
        var form = kept(templates, "form.docx", "Fixed term");
        var copy = kept(signed, "signed.pdf", null);
        assertEquals("Fixed term", get(templates).body().get(0).path("name").asString());
        assertEquals("signed.pdf", get(CONTRACTS + "?employee=E1").body().path("contracts").get(1).path("files").get(0).path("fileName").asString());
        var mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        var file = mvc.perform(MockMvcRequestBuilders.get("/api/v1/hr/contract-files/" + copy).header("X-Dev-User", "maker")).andReturn().getResponse();
        assertEquals("stamped", file.getContentAsString());
        assertTrue(file.getHeader("Content-Disposition").startsWith("attachment"));
        expect(204, "maker", "DELETE", "hr/contract-files/" + form, null);
        expect(404, "maker", "GET", "hr/contract-files/" + form, null);
    }

    /** Half pay. November 2026 has 21 working days, 11 of them from the 16th on. */
    private void suspension() throws Exception {
        refused(400, BAD, "maker", "POST", SUSPENSIONS, suspend("E2", "2026-11-16", 101, false, "Cash missing"));
        refused(400, BAD, "maker", "POST", SUSPENSIONS, suspend("E2", "2026-11-16", 50, false, " "));
        var path = SUSPENSIONS + "/" + created(SUSPENSIONS, suspend("E2", "2026-11-16", 50, false, "Cash missing")).text("id");
        refused(409, "hr.suspension_clash", "maker", "POST", SUSPENSIONS, suspend("E2", "2026-12-01", 0, false, "Again"));
        assertTrue(reminders("2026-11-28").contains("hr.suspension SUS-000001 2026-12-04"));
        assertEquals("Suspended", get("hr/attendance/days/2026-11-17/employees/E2").body().path("day").path("status").asString());
        var slips = created("hr/payroll-runs", "{'period':'2026-11-01','payDate':'2026-11-30'}").body().path("payslips");
        assertEquals(List.of("E1 21000 0", "E2 15500 5.5", "E3 21000 0"), slips.valueStream().map(s -> s.path("employeeCode").asString() + " "
            + plain(s.path("basic").decimalValue()) + " " + plain(s.path("suspendedDays").decimalValue())).toList());
        refused(409, "hr.suspension_pay_fixed", "maker", "PUT", path, suspend("E2", "2026-11-16", 0, false, "Cash missing"));
        expect(200, "maker", "PUT", path, suspend("E2", "2026-11-16", 50, false, "Cash missing at the till"));
        refused(400, BAD, "maker", "POST", path + "/end", "{'endedOn':'2026-11-15','outcome':'Cleared'}");
        // Entered after the payroll of its month: nothing was kept back, so the part can still be corrected.
        var late = SUSPENSIONS + "/" + created(SUSPENSIONS, suspend("E1", "2026-11-30", 50, false, "Late")).text("id");
        assertEquals("false", expect(200, "maker", "PUT", late, suspend("E1", "2026-11-30", 0, false, "Late")).body().path("months").get(0).path("counted").asString());
        expect(200, "maker", "POST", late + "/cancel", "{'reason':'Wrong person'}");
        var month = expect(200, "maker", "POST", path + "/end", "{'endedOn':'2026-12-04','outcome':'Cleared','note':'Nothing found'}").body().path("months").get(0);
        assertEquals(List.of("5.5", "5500"), List.of(plain(month.path("days").decimalValue()), plain(month.path("withheld").decimalValue())));
        refused(409, "hr.suspension_closed", "maker", "POST", path + "/cancel", "{'reason':'Mistake'}");
        refused(409, "hr.suspension_clash", "maker", "POST", SUSPENSIONS, suspend("E2", "2026-12-04", 0, false, "Again"));
    }

    private static String plain(java.math.BigDecimal value) { return value.signum() == 0 ? "0" : value.stripTrailingZeros().toPlainString(); }

    /** E3 has a user. Suspended they cannot sign in or go on with a session; after the last day neither. */
    private void signIn() throws Exception {
        expect(201, null, "POST", "iam/bootstrap", "{'setupToken':'integration-setup-token','userName':'boss','email':'boss@example.test','displayName':'Boss','password':'Root-pass-2026x'}");
        expect(200, "maker", "PUT", "hr/clock/staff/E3", "{'userName':'boss','phone':'+254712345678','mayWorkRemotely':false}");
        var tokens = login(200);
        var boss = "Bearer " + tokens.text("accessToken");
        refused(422, "hr.own_record", boss, "POST", CONTRACTS, "{'employeeCode':'E3','kind':'Permanent','startsOn':'2025-01-01'}");
        var own = created(CONTRACTS, "{'employeeCode':'E3','kind':'Permanent','startsOn':'2025-01-01'}").text("id");
        assertEquals(422, paper(boss, CONTRACTS + "/" + own + "/files", "mine.pdf", null, "x").getStatus());
        refused(422, "hr.own_record", boss, "POST", SUSPENSIONS, suspend("E3", "2026-12-01", 100, false, "Mine"));
        var out = created(SUSPENSIONS, suspend("E3", "2026-12-01", 100, true, "Cash missing"));
        assertEquals("iam.account_closed", login(401).code());
        expect(401, null, "POST", "iam/auth/refresh", "{'refreshToken':'" + tokens.text("refreshToken") + "'}");
        expect(200, "maker", "POST", SUSPENSIONS + "/" + out.text("id") + "/cancel", "{'reason':'Wrong person'}");
        login(200);

        var rehire = "{'code':'%s','hireDate':'2026-12-15','jobTitle':'Supervisor','basicSalary':30000}";
        expect(200, "maker", "PUT", "hr/employees/E3/tax-numbers", "{'kraPin':'A012345678B','idNumber':'12345678'}");
        refused(409, "hr.not_left", "maker", "POST", "hr/employees/E3/rehire", rehire.formatted("E4"));
        expect(200, "maker", "PUT", "hr/employees/E3", "{'name':'Person E3','exitDate':'2026-11-30','basicSalary':21000}");
        assertEquals("iam.account_closed", login(401).code());
        refused(409, "hr.employee_exists", "maker", "POST", "hr/employees/E3/rehire", rehire.formatted("E1"));
        var back = created("hr/employees/E3/rehire", rehire.formatted("E4"));
        assertEquals(List.of("E3", "Person E3", "A012345678B"), List.of(back.text("previousCode"), back.text("name"), back.body().path("taxNumbers").path("kraPin").asString()));
        refused(409, "hr.already_back", "maker", "POST", "hr/employees/E3/rehire", rehire.formatted("E5"));
        login(200); // the user came along
        assertEquals("2026-11-30", get("hr/employees/E3").text("exitDate")); // the old record stays as it was
    }
}
