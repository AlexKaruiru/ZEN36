package com.zen36;

import static org.junit.jupiter.api.Assertions.assertEquals;

import com.zen36.infrastructure.security.SecurityWeb;
import java.math.BigDecimal;
import java.nio.charset.StandardCharsets;
import java.sql.DriverManager;
import java.sql.SQLException;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.junit.jupiter.api.AfterAll;
import org.junit.jupiter.api.Assumptions;
import org.junit.jupiter.api.Tag;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.http.HttpMethod;
import org.springframework.test.annotation.DirtiesContext;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import org.springframework.web.context.WebApplicationContext;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/**
 * Base for API tests: the whole application in memory on a throw-away PostgreSQL database per class, like PostgresApiFixture
 * in .NET. Callers are dev users (X-Dev-User) or a real token ("Bearer ..."). JSON in tests may use single quotes.
 */
@Tag("integration")
@SpringBootTest
@DirtiesContext // the next class gets its own context and database
public abstract class ApiTest {

    protected static PostgresTestDatabase db;

    @Autowired
    protected WebApplicationContext context;

    private MockMvc mvc;

    @DynamicPropertySource
    static void settings(DynamicPropertyRegistry registry) throws Exception {
        db = PostgresTestDatabase.createOrNull();
        Assumptions.assumeTrue(db != null, "No PostgreSQL configured (application-local.yml or ZEN36_TEST_PG_URL)");
        registry.add("spring.datasource.url", () -> db.url);
        registry.add("spring.datasource.username", () -> db.user);
        registry.add("spring.datasource.password", () -> db.password);
        registry.add("zen36.database.migrate-on-startup", () -> "true");
        registry.add("zen36.workers.enabled", () -> "false"); // tests call them themselves
        registry.add("zen36.auth.dev-mode", () -> "true");
        registry.add("zen36.iam.password-hash-iterations", () -> "100000");
        registry.add("zen36.iam.bootstrap-token", () -> "integration-setup-token");
        registry.add("zen36.iam.branches", () -> "true");
        registry.add("zen36.ledger.realized-fx-account-code", () -> "7000");
        registry.add("zen36.ledger.retained-earnings-account-code", () -> "3000");
    }

    @AfterAll
    static void drop() throws Exception {
        if (db != null) {
            db.drop();
        }
    }

    public record Reply(int status, JsonNode body) {
        public String text(String field) { return body.path(field).isNull() ? null : body.path(field).asString(); }

        public String code() { return body == null ? null : body.path("code").asString(); }

        public BigDecimal number(String field) { return body.path(field).decimalValue().stripTrailingZeros(); }
    }

    /** who: null = nobody, "Bearer x" = a token, "Key x" = an outside app ("Key x y": with Idempotency-Key y), else a dev user name. */
    protected Reply send(String who, String method, String path, String json) throws Exception {
        if (mvc == null) {
            mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        }
        var request = MockMvcRequestBuilders.request(HttpMethod.valueOf(method), "/api/v1/" + path).contentType("application/json");
        if (who != null) {
            var key = who.startsWith("Key ") ? who.split(" ") : null;
            request.header(who.startsWith("Bearer ") ? "Authorization" : key != null ? "X-Api-Key" : "X-Dev-User", key != null ? key[1] : who);
            if (key != null && key.length > 2) {
                request.header("Idempotency-Key", key[2]);
            }
        }
        if (json != null) {
            request.content(json.replace('\'', '"'));
        }
        var response = mvc.perform(request).andReturn().getResponse();
        var body = response.getContentAsString(StandardCharsets.UTF_8);
        return new Reply(response.getStatus(), body.isEmpty() ? null : JsonMapper.shared().readTree(body));
    }

    protected Reply expect(int status, String who, String method, String path, String json) throws Exception {
        var reply = send(who, method, path, json);
        assertEquals(status, reply.status(), method + " " + path + ": " + reply.body());
        return reply;
    }

    protected void refused(int status, String code, String who, String method, String path, String json) throws Exception {
        assertEquals(code, expect(status, who, method, path, json).code());
    }

    protected static BigDecimal d(String value) { return new BigDecimal(value).stripTrailingZeros(); }

    /** "code debit credit" per account of a journal. */
    protected static List<String> journalLines(String journalId) throws Exception {
        try (var c = DriverManager.getConnection(db.url, db.user, db.password); var s = c.prepareStatement(
            "SELECT account_code, SUM(debit), SUM(credit) FROM ledger.journal_lines WHERE journal_entry_id = ? GROUP BY account_code ORDER BY account_code")) {
            s.setObject(1, UUID.fromString(journalId));
            var rows = new ArrayList<String>();
            try (var rs = s.executeQuery()) {
                while (rs.next()) {
                    rows.add(rs.getString(1) + " " + plain(rs.getBigDecimal(2)) + " " + plain(rs.getBigDecimal(3)));
                }
            }
            return rows;
        }
    }

    private static String plain(BigDecimal value) { return value.stripTrailingZeros().toPlainString(); }

    protected static boolean sqlRefused(String sql) throws Exception {
        try (var c = DriverManager.getConnection(db.url, db.user, db.password); var s = c.createStatement()) {
            s.execute(sql);
            return false;
        } catch (SQLException e) {
            return true;
        }
    }

    protected static String scalar(String sql) throws Exception {
        try (var c = DriverManager.getConnection(db.url, db.user, db.password); var s = c.createStatement(); var rs = s.executeQuery(sql)) {
            return rs.next() ? rs.getString(1) : null;
        }
    }

    /** Entered by "maker". */
    protected Reply created(String path, String json) throws Exception { return expect(201, "maker", "POST", path, json); }

    protected Reply get(String path) throws Exception { return expect(200, "maker", "GET", path, null); }

    protected Reply approve(String who, String path) throws Exception { return expect(200, who, "POST", path + "/approve", "{'remarks':'ok'}"); }

    /** Debits less credits of an account over all journals. */
    protected static BigDecimal balance(String account) throws Exception {
        return d(scalar("SELECT COALESCE(SUM(debit - credit), 0) FROM ledger.journal_lines WHERE account_code = '" + account + "'"));
    }

    protected static void balances(String... accountAndBalance) throws Exception {
        var found = new ArrayList<String>();
        for (var a : accountAndBalance) {
            var account = a.split(" ")[0];
            found.add(account + " " + balance(account).toPlainString());
        }
        assertEquals(List.of(accountAndBalance), found);
    }

    /** Currency, tax V16, supplier S1 ("Paper Mills Ltd"), customer C1 ("City School"), warehouse MAIN and item PAPER, as the .NET buying and selling tests have. */
    protected void tradingSetup() throws Exception {
        accounts("1100 Asset", "1200 Asset", "1300 Asset", "2100 Liability", "2150 Liability", "2200 Liability", "4000 Income", "5100 Expense", "5200 Expense", "5900 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        created("ledger/currencies", "{'code':'USD','name':'US dollar','decimalPlaces':2,'isBase':false}");
        created("ledger/tax-codes", "{'code':'V16','name':'VAT 16%','rate':16,'outputAccountCode':'2200','inputAccountCode':'1300'}");
        approve("checker", "ledger/tax-codes/V16");
        created("ledger/ap/suppliers", "{'code':'S1','name':'Paper Mills Ltd','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':30}");
        created("ledger/ar/customers", "{'code':'C1','name':'City School','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':30}");
        created("inv/warehouses", "{'code':'MAIN','name':'Main store'}");
        created("inv/items", "{'code':'PAPER','name':'A4 paper ream','unit':'ream','inventoryAccountCode':'1200','adjustmentAccountCode':'5900','reorderLevel':10}");
    }

    /** Paper in the main store: "quantity worth value". */
    protected String paper() throws Exception {
        var row = get("inv/balances?itemCode=PAPER&warehouseCode=MAIN&includeZero=true").body().get(0);
        return row.path("quantity").decimalValue().stripTrailingZeros().toPlainString() + " worth " + row.path("value").decimalValue().stripTrailingZeros().toPlainString();
    }

    protected void accounts(String... codeAndType) throws Exception {
        for (var a : codeAndType) {
            var p = a.split(" ");
            expect(201, "maker", "POST", "ledger/accounts", "{'code':'%s','name':'Account %s','type':'%s'}".formatted(p[0], p[0], p[1]));
        }
    }
}
