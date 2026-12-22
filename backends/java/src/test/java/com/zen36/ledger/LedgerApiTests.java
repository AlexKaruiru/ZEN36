package com.zen36.ledger;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.PostgresTestDatabase;
import com.zen36.infrastructure.security.SecurityWeb;
import java.sql.DriverManager;
import java.sql.SQLException;
import org.junit.jupiter.api.AfterAll;
import org.junit.jupiter.api.Assumptions;
import org.junit.jupiter.api.Tag;
import org.junit.jupiter.api.Test;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import org.springframework.web.context.WebApplicationContext;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/**
 * The Java ledger through its HTTP API on PostgreSQL, the same checks as the .NET LedgerApiTests and FiscalPeriodApiTests:
 * migrations from db/postgres, JPA validated against them, accounts, journals (numbering, balance, reversal), periods
 * (overlap, closed period refuses posting), problem+json codes, audit rows and the SQL guards.
 */
@Tag("integration")
@SpringBootTest // in memory, no socket: like WebApplicationFactory in .NET
class LedgerApiTests {

    private static PostgresTestDatabase db;

    @Autowired
    WebApplicationContext context;

    private MockMvc mvc;

    @DynamicPropertySource
    static void database(DynamicPropertyRegistry registry) throws Exception {
        db = PostgresTestDatabase.createOrNull();
        Assumptions.assumeTrue(db != null, "No PostgreSQL configured (application-local.yml or ZEN36_TEST_PG_URL)");
        registry.add("spring.datasource.url", () -> db.url);
        registry.add("spring.datasource.username", () -> db.user);
        registry.add("spring.datasource.password", () -> db.password);
        registry.add("zen36.database.migrate-on-startup", () -> "true");
        registry.add("zen36.auth.dev-mode", () -> "true");
    }

    @AfterAll
    static void drop() throws Exception {
        if (db != null) {
            db.drop();
        }
    }

    private record Reply(int status, JsonNode body) { }

    private Reply send(String method, String path, String json) throws Exception {
        if (mvc == null) {
            mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        }
        var request = MockMvcRequestBuilders.request(org.springframework.http.HttpMethod.valueOf(method), "/api/v1/" + path).header("X-Dev-User", "maker").contentType("application/json");
        if (json != null) {
            request.content(json);
        }
        var response = mvc.perform(request).andReturn().getResponse();
        var body = response.getContentAsString(java.nio.charset.StandardCharsets.UTF_8);
        return new Reply(response.getStatus(), body.isEmpty() ? null : JsonMapper.shared().readTree(body));
    }

    private String account(String code, String type) throws Exception {
        var r = send("POST", "ledger/accounts", "{\"code\":\"" + code + "\",\"name\":\"Account " + code + "\",\"type\":\"" + type + "\"}");
        assertEquals(201, r.status(), String.valueOf(r.body()));
        return r.body().get("id").asString();
    }

    private Reply journal(String date, String debitId, String creditId, String debit, String credit) throws Exception {
        return send("POST", "ledger/journals", """
            {"entryDate":"%s","reference":"R1","description":"Test","lines":[{"accountId":"%s","debit":%s,"credit":0},{"accountId":"%s","debit":0,"credit":%s}]}
            """.formatted(date, debitId, debit, creditId, credit));
    }

    private void sqlRefused(String sql) {
        assertThrows(SQLException.class, () -> {
            try (var c = DriverManager.getConnection(db.url, db.user, db.password); var s = c.createStatement()) {
                s.execute(sql);
            }
        }, sql);
    }

    @Test
    void accounts_journals_periods_behave_like_dotnet() throws Exception {
        var cash = account("1010", "Asset");
        var sales = account("4000", "Income");
        var dup = send("POST", "ledger/accounts", "{\"code\":\"1010\",\"name\":\"Again\",\"type\":\"Asset\"}");
        assertEquals(409, dup.status());
        assertEquals("ledger.account_code_taken", dup.body().get("code").asString());
        assertEquals(400, send("POST", "ledger/accounts", "{\"code\":\"\",\"name\":\"X\",\"type\":\"Asset\"}").status());
        var list = send("GET", "ledger/accounts", null).body();
        assertEquals("1010", list.get(0).get("code").asString());
        assertEquals("Income", list.get(1).get("type").asString());

        var first = journal("2026-12-10", cash, sales, "1500.50", "1500.50");
        assertEquals(201, first.status(), String.valueOf(first.body()));
        assertEquals(1, first.body().get("number").asLong());
        assertEquals("Posted", first.body().get("status").asString());
        assertEquals(0, first.body().get("totalDebit").decimalValue().compareTo(new java.math.BigDecimal("1500.50")));
        var unbalanced = journal("2026-12-10", cash, sales, "100", "90");
        assertEquals(422, unbalanced.status());
        assertEquals("ledger.journal_unbalanced", unbalanced.body().get("code").asString());
        assertEquals("ledger.account_not_found", journal("2026-12-10", cash, "00000000-0000-0000-0000-000000000001", "1", "1").body().get("code").asString());
        assertEquals("ledger.line_amount_invalid", journal("2026-12-10", cash, sales, "1.00001", "1.00001").body().get("code").asString());

        var id = first.body().get("id").asString();
        var reversal = send("POST", "ledger/journals/" + id + "/reverse", "{\"entryDate\":\"2026-12-11\",\"description\":null}");
        assertEquals(201, reversal.status(), String.valueOf(reversal.body()));
        assertEquals(2, reversal.body().get("number").asLong());
        assertEquals("Reversal of journal 1", reversal.body().get("description").asString());
        assertEquals(id, reversal.body().get("reversesJournalId").asString());
        assertEquals("Reversed", send("GET", "ledger/journals/" + id, null).body().get("status").asString());
        assertEquals(409, send("POST", "ledger/journals/" + id + "/reverse", "{\"entryDate\":\"2026-12-11\"}").status());
        assertEquals(404, send("GET", "ledger/journals/00000000-0000-0000-0000-000000000001", null).status());

        var period = send("POST", "ledger/periods", "{\"code\":\"2030-01\",\"startDate\":\"2030-01-01\",\"endDate\":\"2030-01-31\"}");
        assertEquals(201, period.status(), String.valueOf(period.body()));
        assertEquals("ledger.period_overlaps", send("POST", "ledger/periods", "{\"code\":\"2030-Q1\",\"startDate\":\"2030-01-15\",\"endDate\":\"2030-03-31\"}").body().get("code").asString());
        assertEquals("ledger.period_dates_invalid", send("POST", "ledger/periods", "{\"code\":\"BAD\",\"startDate\":\"2030-05-02\",\"endDate\":\"2030-05-01\"}").body().get("code").asString());
        var periodId = period.body().get("id").asString();
        assertEquals("Closed", send("POST", "ledger/periods/" + periodId + "/close", null).body().get("status").asString());
        assertEquals(409, send("POST", "ledger/periods/" + periodId + "/close", null).status());
        assertEquals("ledger.period_closed", journal("2030-01-10", cash, sales, "5", "5").body().get("code").asString());
        assertEquals("Open", send("POST", "ledger/periods/" + periodId + "/reopen", null).body().get("status").asString());
        assertEquals(3, journal("2030-01-10", cash, sales, "5", "5").body().get("number").asLong()); // the refused post used no number

        try (var c = DriverManager.getConnection(db.url, db.user, db.password); var s = c.createStatement();
             var rs = s.executeQuery("SELECT count(*) FILTER (WHERE action = 'Created'), count(*) FILTER (WHERE action = 'Modified'), min(changed_by) FROM ledger.audit_log")) {
            rs.next();
            assertTrue(rs.getInt(1) >= 6, "created rows " + rs.getInt(1)); // 2 accounts, 3 journals... and the period
            assertEquals(3, rs.getInt(2)); // reversed journal, close, reopen
            assertEquals("maker", rs.getString(3));
        }

        sqlRefused("UPDATE ledger.journal_lines SET debit = 1");
        sqlRefused("DELETE FROM ledger.journal_entries");
        sqlRefused("UPDATE ledger.journal_entries SET description = 'changed'");
    }
}
