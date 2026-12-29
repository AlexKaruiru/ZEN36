package com.zen36.reporting;

import static com.zen36.infrastructure.reports.ReportDataset.row;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition.ReportColumn;
import com.zen36.infrastructure.reports.ReportDefinition.ReportParameter;
import com.zen36.infrastructure.reports.ReportSource;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.security.SecurityWeb;
import com.zen36.reporting.application.DueReports;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.time.LocalDate;
import java.time.YearMonth;
import java.time.ZoneOffset;
import java.util.List;
import java.util.Map;
import java.util.stream.Stream;
import org.junit.jupiter.api.Test;
import org.springframework.boot.test.context.TestConfiguration;
import org.springframework.context.annotation.Bean;
import org.springframework.test.context.TestPropertySource;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;

/** The .NET stories of Reporting on the Java backend: every module's reports, parameters, files, whose runs and schedules one sees, and schedules that run for their owner. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,tax,hr,bnk,prj,desk,rpt", "zen36.reporting.preview-rows=2"})
class ReportingApiTests extends ApiTest {

    private static final String REPORTS = "rpt/reports/";
    private static final String SCHEDULES = "rpt/schedules";
    private static final String FROM = "{'parameters':{'from':'2026-12-01'}}";

    private static LocalDate lastFrom;
    private static List<String> lastUnits;

    /** A report with texts that are dangerous in a file. */
    @TestConfiguration
    static class Reports {

        @Bean
        ReportSource testReports() {
            return new ReportSource() {
                @Override
                public List<ReportDefinition> reports() {
                    return List.of(new ReportDefinition("test.sales", "Sales", "test", "fin.reports.view", "Test",
                        List.of(ReportParameter.needed("from", "From", ParameterType.Date), ReportParameter.of("min", "Minimum", ParameterType.Number)),
                        List.of(ReportColumn.text("name", "Name"), ReportColumn.money("amount", "Amount"), ReportColumn.date("on", "On"))));
                }

                @Override
                public ReportDataset run(String code, ReportArgs args) {
                    lastFrom = args.date("from");
                    lastUnits = CurrentUser.get().orgUnits();
                    if (BigDecimal.TEN.equals(args.number("min"))) {
                        throw new IllegalStateException("broken");
                    }
                    return ReportDataset.of(Stream.of(row("=HYPERLINK(1)", new BigDecimal("1000"), LocalDate.of(2026, 12, 1)), row("Smith, \"J\"", new BigDecimal("-5.25"), null),
                        row("<script>", BigDecimal.ZERO, null))).withTotals(null, new BigDecimal("994.75"), null);
                }
            };
        }
    }

    private String accountant;
    private String viewer;

    private String signIn(String user) throws Exception {
        return "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'" + user + "','password':'123456'}").text("accessToken");
    }

    private String file(Reply run) throws Exception {
        var mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        var answer = mvc.perform(MockMvcRequestBuilders.get("/api/v1/rpt/runs/" + run.text("id") + "/file").header("X-Dev-User", "maker")).andReturn().getResponse();
        assertEquals("200 " + run.text("fileName"), answer.getStatus() + " " + answer.getHeader("Content-Disposition").replaceAll(".*filename=\"([^\"]*)\".*", "$1"));
        return new String(answer.getContentAsByteArray(), StandardCharsets.UTF_8);
    }

    private Reply run(int status, String code, String parameters) throws Exception { return expect(status, "maker", "POST", REPORTS + code + "/run", "{'parameters':{" + parameters + "}}"); }

    private int due() throws Exception {
        assertFalse(sqlRefused("UPDATE rpt.report_schedules SET next_run_at = now() - interval '1 hour'"));
        return CurrentUser.runAs("system:report-scheduler", context.getBean(DueReports.class)::run);
    }

    @Test
    void reportsFromTheScreenToTheSchedule() throws Exception {
        context.getBean(DemoUserSeeder.class).seed("123456");
        accountant = signIn("accountant");
        viewer = signIn("cashier");
        everyModulesReports();
        parameters();
        files();
        schedules();
        dueSchedules();
        assertTrue(sqlRefused("UPDATE rpt.report_files SET content = 'x'::bytea"));
        assertTrue(sqlRefused("DELETE FROM rpt.report_runs"));
        assertTrue(sqlRefused("UPDATE rpt.report_schedules SET owner = 'x'"));
    }

    private void everyModulesReports() throws Exception {
        accounts("1010 Asset", "4000 Income");
        var ids = get("ledger/accounts").body();
        var lines = "{'accountId':'%s','debit':%s,'credit':%s}";
        created("ledger/journals", "{'entryDate':'2026-12-10','description':'Cash sale','lines':[" + lines.formatted(ids.get(0).path("id").asString(), "7500", "0") + ","
            + lines.formatted(ids.get(1).path("id").asString(), "0", "7500") + "]}");
        var all = get("rpt/reports").body();
        assertEquals(17, all.size());
        for (var r : all) {
            var given = r.path("parameters").valueStream().map(p -> p.path("name").asString()).filter(n -> !n.equals("status") && !n.equals("project") && !n.equals("min"))
                .map(n -> "'" + n + "':'" + (n.equals("year") ? "@year" : n.equals("month") ? "@month" : n.equals("from") ? "2026-12-01" : "2026-12-31") + "'").toList();
            run("prj.tasks".equals(r.path("code").asString()) ? 400 : 200, r.path("code").asString(), String.join(",", given));
        }
        run(404, "prj.tasks", "'project':'NONE'");
        assertEquals("prj.invalid", run(400, "prj.summary", "'status':'Lost'").code());
        var balance = run(200, "fin.trial_balance", "'to':'2026-12-31'").body();
        assertEquals("[\"1010\",\"Account 1010\",\"Asset\",7500.0,0]", balance.path("rows").path(0).toString().replaceAll("\\b0\\.0+\\b", "0"));
        assertEquals("To 2026-12-31", balance.path("notes").path(0).asString());

        // Only what one's role allows.
        assertEquals(0, expect(200, viewer, "GET", "rpt/reports", null).body().size());
        refused(403, "rpt.report_not_allowed", viewer, "POST", REPORTS + "test.sales/run", FROM);
        refused(404, "rpt.report_not_found", "maker", "GET", REPORTS + "no.such", null);
        var shown = expect(200, accountant, "POST", REPORTS + "test.sales/run", FROM).body();
        assertEquals("2 of 3 true", shown.path("rows").size() + " of " + shown.path("totalRows").asInt() + " " + shown.path("truncated").asBoolean());
    }

    private String min(String text) throws Exception { return run(200, "test.sales", "'FROM':'@today','min':'" + text + "'").body().path("parameters").path("min").asString(); }

    private void parameters() throws Exception {
        var missing = run(400, "test.sales", "");
        assertEquals("rpt.parameter_invalid From is required.", missing.code() + " " + missing.body().path("errors").path("from").path(0).asString());
        for (var wrong : List.of("'from':'21/12/2026'", "'from':'2026-02-31'", "'from':'@today','branch':'x'", "'from':'@today','min':'ten'")) {
            assertEquals("rpt.parameter_invalid", run(400, "test.sales", wrong).code());
        }
        var today = BusinessTime.today();
        var month = YearMonth.from(today);
        for (var e : Map.of("@yesterday", today.minusDays(1), "@monthEnd", month.atEndOfMonth(), "@prevMonthStart", month.minusMonths(1).atDay(1), "@prevMonthEnd", month.atDay(1).minusDays(1),
            "@prevYearEnd", LocalDate.of(today.getYear() - 1, 12, 31)).entrySet()) {
            run(200, "test.sales", "'from':'" + e.getKey() + "'");
            assertEquals(e.getValue(), lastFrom, e.getKey());
        }
        var before = today.minusMonths(1);
        assertEquals("1250.5 " + today.getYear() + " " + before.getMonthValue() + " " + before.getYear(), min("1,250.5") + " " + min("@year") + " " + min("@prevMonth") + " " + min("@prevMonthYear"));
    }

    private Reply export(int status, String who, String format) throws Exception {
        return expect(status, who, "POST", REPORTS + "test.sales/export", "{'format':'" + format + "','parameters':{'from':'2026-12-01'}}");
    }

    private void files() throws Exception {
        var csv = export(201, accountant, "CSV");
        assertEquals("Succeeded 3 64 csv", csv.text("status") + " " + csv.text("rowCount") + " " + csv.text("sha256").length() + " " + csv.text("format"));
        assertEquals("\uFEFFName,Amount,On\r\n'=HYPERLINK(1),1000,2026-12-01\r\n\"Smith, \"\"J\"\"\",-5.25,\r\n<script>,0,\r\n,994.75,\r\n", file(csv));
        var page = file(export(201, accountant, "html"));
        assertTrue(page.contains("<td class=\"n\">1,000.00</td><td>01 Dec 2026</td>") && page.contains("&lt;script&gt;") && !page.contains("<script>"), page);
        assertTrue(page.contains("From: 2026-12-01<br>Generated ") && page.contains(" by accountant</p>"), page);
        assertEquals("rpt.format_unknown", export(400, accountant, "pdf").code());

        // Kept for the one who asked, and for those who may see all.
        refused(404, "rpt.run_not_found", viewer, "GET", "rpt/runs/" + csv.text("id"), null);
        assertEquals("0 2 2 0", expect(200, viewer, "GET", "rpt/runs", null).body().size() + " " + expect(200, accountant, "GET", "rpt/runs", null).body().size() + " " + get("rpt/runs").body().size()
            + " " + get("rpt/runs?reportCode=fin.trial_balance").body().size());
    }

    private void schedules() throws Exception {
        var monthly = "{'name':'Monthly TB','reportCode':'fin.trial_balance','format':'csv','parameters':{},'frequency':'Monthly','timeOfDayUtc':'05:00:00','dayOfMonth':1}";
        expect(403, viewer, "POST", SCHEDULES, monthly);
        refused(400, "rpt.schedule_invalid", accountant, "POST", SCHEDULES, monthly.replace(":1}", ":31}"));
        refused(400, "rpt.schedule_invalid", accountant, "POST", SCHEDULES, monthly.replace("Monthly'", "Weekly'"));
        refused(400, "rpt.format_unknown", accountant, "POST", SCHEDULES, monthly.replace("csv", "pdf"));
        var made = expect(201, accountant, "POST", SCHEDULES, monthly);
        var next = YearMonth.now(ZoneOffset.UTC).plusMonths(1).atDay(1);
        assertEquals("05:00:00 accountant " + next + "T05:00:00", made.text("timeOfDayUtc") + " " + made.text("owner") + " " + made.text("nextRunAt").substring(0, 19));
        var one = SCHEDULES + "/" + made.text("id");
        var weekly = "{'name':'Weekly TB','parameters':{'to':'@today'},'frequency':'Weekly','timeOfDayUtc':'04:00:00','dayOfWeek':'Monday'}";
        refused(404, "rpt.schedule_not_found", "maker", "PUT", one, weekly); // not the owner's
        var moved = expect(200, accountant, "PUT", one, weekly);
        assertEquals("Weekly TB Monday null @today", moved.text("name") + " " + moved.text("dayOfWeek") + " " + moved.text("dayOfMonth") + " " + moved.body().path("parameters").path("to").asString());
        assertEquals("MONDAY", LocalDate.parse(moved.text("nextRunAt").substring(0, 10)).getDayOfWeek().name());
        assertEquals("false", expect(200, "maker", "POST", one + "/active", "{'isActive':false}").text("isActive")); // may see all
        assertEquals(0, due());
        assertEquals("0 1", expect(200, viewer, "GET", SCHEDULES, null).body().size() + " " + get(SCHEDULES).body().size());
    }

    private Reply last() throws Exception { return new Reply(200, get("rpt/runs").body().get(0)); }

    private void dueSchedules() throws Exception {
        var daily = expect(201, accountant, "POST", SCHEDULES, "{'name':'Daily sales','reportCode':'test.sales','format':'csv','parameters':{'from':'@yesterday'},'timeOfDayUtc':'06:00:00'}");
        var one = SCHEDULES + "/" + daily.text("id");
        assertEquals("Daily 1", daily.text("frequency") + " " + due());
        assertEquals(0, CurrentUser.runAs("system:report-scheduler", context.getBean(DueReports.class)::run)); // once each time
        var yesterday = BusinessTime.today().minusDays(1);
        assertEquals("accountant Succeeded " + yesterday, last().text("requestedBy") + " " + last().text("status") + " " + last().body().path("parameters").path("from").asString());
        assertEquals(last().text("id"), get(SCHEDULES).body().get(0).path("lastRunId").asString());
        assertEquals(null, lastUnits);

        // Something breaks: the run says so, and the next time it is tried again.
        expect(200, accountant, "PUT", one, "{'name':'Daily sales','parameters':{'from':'@yesterday','min':'10'},'timeOfDayUtc':'06:00:00'}");
        assertEquals(1, due());
        assertEquals("Failed The report failed; see the server log.", last().text("status") + " " + last().text("error"));
        refused(404, "rpt.run_no_file", "maker", "GET", "rpt/runs/" + last().text("id") + "/file", null);

        // The owner's account is closed.
        assertFalse(sqlRefused("UPDATE iam.users SET is_disabled = true WHERE user_name = 'accountant'"));
        assertEquals(1, due());
        assertEquals("Failed You may not run report 'test.sales'.", last().text("status") + " " + last().text("error"));
        assertEquals("3 3", scalar("SELECT COUNT(*) FROM rpt.report_runs WHERE schedule_id IS NOT NULL") + " " + scalar("SELECT COUNT(*) FROM rpt.report_files"));
    }
}
