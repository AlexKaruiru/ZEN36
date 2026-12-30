package com.zen36.identity;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.PostgresTestDatabase;
import com.zen36.identity.application.PasswordHasher;
import com.zen36.infrastructure.security.SecurityWeb;
import java.nio.charset.StandardCharsets;
import java.sql.DriverManager;
import java.util.UUID;
import org.junit.jupiter.api.AfterAll;
import org.junit.jupiter.api.Assumptions;
import org.junit.jupiter.api.Tag;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.http.HttpMethod;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.web.servlet.MockMvc;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import org.springframework.web.context.WebApplicationContext;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/**
 * Java sign-in on PostgreSQL with real tokens (dev mode off), same checks as the .NET IdentityApiTests: a user whose
 * password hash was written by .NET signs in, permissions come from the role, 401 without or with a bad token, 403
 * without the permission, refresh rotation and reuse detection, logout, lockout after 3 wrong passwords, password rules,
 * history and change, security events.
 */
@Tag("integration")
@SpringBootTest
class IdentityApiTests {

    /** Written by the .NET backend for password "123456" (demo user on zen36_dev). */
    static final String DOTNET_HASH = "pbkdf2-sha256$600000$bpUa3W6V6aZUtPV1UtLNnQ==$MuQSDjABN0g7BfIeYiV8RjeQ8H9aRZv05n8f0kmvcI0=";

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
        registry.add("zen36.auth.dev-mode", () -> "false");
        registry.add("zen36.iam.password-hash-iterations", () -> "100000");
    }

    @AfterAll
    static void drop() throws Exception {
        if (db != null) {
            db.drop();
        }
    }

    private record Reply(int status, JsonNode body) { }

    private Reply send(String method, String path, String json, String token) throws Exception {
        if (mvc == null) {
            mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        }
        var request = MockMvcRequestBuilders.request(HttpMethod.valueOf(method), "/api/v1/" + path).contentType("application/json");
        if (token != null) {
            request.header("Authorization", "Bearer " + token);
        }
        if (json != null) {
            request.content(json);
        }
        var response = mvc.perform(request).andReturn().getResponse();
        var body = response.getContentAsString(StandardCharsets.UTF_8);
        return new Reply(response.getStatus(), body.isEmpty() ? null : JsonMapper.shared().readTree(body));
    }

    private Reply login(String user, String password) throws Exception {
        return send("POST", "iam/auth/login", "{\"userName\":\"" + user + "\",\"password\":\"" + password + "\"}", null);
    }

    private static void sql(String sql, Object... args) throws Exception {
        try (var c = DriverManager.getConnection(db.url, db.user, db.password); var s = c.prepareStatement(sql)) {
            for (var i = 0; i < args.length; i++) {
                s.setObject(i + 1, args[i]);
            }
            s.execute();
        }
    }

    private static long count(String sql) throws Exception {
        try (var c = DriverManager.getConnection(db.url, db.user, db.password); var s = c.createStatement(); var rs = s.executeQuery(sql)) {
            rs.next();
            return rs.getLong(1);
        }
    }

    /** A user approved and active, with a role, as .NET's user admin leaves it. */
    private static void user(String name, String hash, String roleCode, String... permissions) throws Exception {
        var role = UUID.randomUUID();
        var userId = UUID.randomUUID();
        sql("INSERT INTO iam.roles (id, code, name, activated_at, created_by, created_at, is_deleted, status) VALUES (?, ?, ?, now(), 'test', now(), false, 'Approved')",
            role, roleCode, roleCode);
        for (var p : permissions) {
            sql("INSERT INTO iam.role_permissions (id, role_id, permission, is_proposed) VALUES (?, ?, ?, false)", UUID.randomUUID(), role, p);
        }
        sql("INSERT INTO iam.users (id, user_name, email, display_name, is_disabled, activated_at, created_by, created_at, is_deleted, status)"
            + " VALUES (?, ?, ?, ?, false, now(), 'test', now(), false, 'Approved')", userId, name, name + "@example.test", "User " + name);
        sql("INSERT INTO iam.user_roles (id, user_id, role_id, is_proposed) VALUES (?, ?, ?, false)", UUID.randomUUID(), userId, role);
        sql("INSERT INTO iam.user_credentials (id, password_hash, password_changed_at, must_change_password, failed_attempts, password_never_expires)"
            + " VALUES (?, ?, now(), false, 0, true)", userId, hash);
    }

    @Test
    void hash_written_by_dotnet_verifies_in_java() {
        var hasher = new PasswordHasher(600_000);
        assertTrue(hasher.verify(DOTNET_HASH, "123456").ok());
        assertFalse(hasher.verify(DOTNET_HASH, "1234567").ok());
        assertTrue(hasher.verify(hasher.hash("Secret123x"), "Secret123x").ok());
    }

    @Test
    void sign_in_tokens_permissions_and_sessions() throws Exception {
        user("clerk", DOTNET_HASH, "CLERK", "fin.accounts.view");
        user("victim", DOTNET_HASH, "NOTHING");

        assertEquals(401, send("GET", "ledger/accounts", null, null).status()); // no dev shortcut
        assertEquals(401, send("GET", "ledger/accounts", null, "not.a.token").status());
        assertEquals("iam.invalid_credentials", login("clerk", "wrong").body().get("code").asString());
        assertEquals("iam.invalid_credentials", login("nobody", "123456").body().get("code").asString());

        var tokens = login("CLERK", "123456"); // user names are matched lower-case
        assertEquals(200, tokens.status(), String.valueOf(tokens.body()));
        var access = tokens.body().get("accessToken").asString();
        var refresh = tokens.body().get("refreshToken").asString();
        assertEquals(200, send("GET", "ledger/accounts", null, access).status());
        var refused = send("POST", "ledger/accounts", "{\"code\":\"1\",\"name\":\"x\",\"type\":\"Asset\"}", access);
        assertEquals(403, refused.status());
        assertEquals("auth.permission_required", refused.body().get("code").asString());
        var me = send("GET", "iam/me", null, access).body();
        assertEquals("clerk", me.get("userName").asString());
        assertEquals(1, me.get("permissions").size());
        assertEquals("fin.accounts.view", me.get("permissions").get(0).asString());

        // ---- Refresh rotates; the old refresh token coming back ends the whole family.
        var rotated = send("POST", "iam/auth/refresh", "{\"refreshToken\":\"" + refresh + "\"}", null);
        assertEquals(200, rotated.status(), String.valueOf(rotated.body()));
        var refresh2 = rotated.body().get("refreshToken").asString();
        assertEquals(401, send("POST", "iam/auth/refresh", "{\"refreshToken\":\"" + refresh + "\"}", null).status());
        assertEquals(401, send("POST", "iam/auth/refresh", "{\"refreshToken\":\"" + refresh2 + "\"}", null).status()); // family ended

        // ---- Password change: wrong current, weak, then a good one; old sessions end.
        var session = login("clerk", "123456").body();
        var bearer = session.get("accessToken").asString();
        assertEquals("iam.invalid_credentials", send("POST", "iam/auth/change-password", "{\"currentPassword\":\"x\",\"newPassword\":\"Better12345\"}", bearer).body().get("code").asString());
        assertEquals("iam.password_weak", send("POST", "iam/auth/change-password", "{\"currentPassword\":\"123456\",\"newPassword\":\"short1\"}", bearer).body().get("code").asString());
        assertEquals("iam.password_weak", send("POST", "iam/auth/change-password", "{\"currentPassword\":\"123456\",\"newPassword\":\"myclerk12345\"}", bearer).body().get("code").asString());
        assertEquals(204, send("POST", "iam/auth/change-password", "{\"currentPassword\":\"123456\",\"newPassword\":\"Better12345\"}", bearer).status());
        assertEquals(401, send("POST", "iam/auth/refresh", "{\"refreshToken\":\"" + session.get("refreshToken").asString() + "\"}", null).status());
        assertEquals("iam.password_reused", send("POST", "iam/auth/change-password", "{\"currentPassword\":\"Better12345\",\"newPassword\":\"Better12345\"}",
            login("clerk", "Better12345").body().get("accessToken").asString()).body().get("code").asString());

        // ---- Logout revokes the session.
        var last = login("clerk", "Better12345").body();
        assertEquals(204, send("POST", "iam/auth/logout", "{\"refreshToken\":\"" + last.get("refreshToken").asString() + "\"}", null).status());
        assertEquals(401, send("POST", "iam/auth/refresh", "{\"refreshToken\":\"" + last.get("refreshToken").asString() + "\"}", null).status());

        // ---- Three wrong passwords lock the account; the right one then says locked.
        for (var i = 0; i < 3; i++) {
            assertEquals(401, login("victim", "nope").status());
        }
        assertEquals("iam.account_locked", login("victim", "123456").body().get("code").asString());

        assertEquals(1, count("SELECT count(*) FROM iam.security_events WHERE kind = 'LockedOut' AND user_name = 'victim'"));
        assertEquals(1, count("SELECT count(*) FROM iam.security_events WHERE kind = 'RefreshReuseDetected'"));
        assertEquals(1, count("SELECT count(*) FROM iam.security_events WHERE kind = 'PasswordChanged'"));
        assertEquals(5, count("SELECT count(*) FROM iam.security_events WHERE kind = 'LoginFailed'")); // wrong password, unknown user, 3 for victim
        assertEquals(1, count("SELECT count(*) FROM iam.security_events WHERE kind = 'LoggedOut'"));
        assertEquals("Healthy", mvc.perform(MockMvcRequestBuilders.get("/health")).andReturn().getResponse().getContentAsString());
        var jwks = mvc.perform(MockMvcRequestBuilders.get("/.well-known/jwks.json")).andReturn().getResponse();
        assertEquals(200, jwks.getStatus());
        assertEquals("RS256", JsonMapper.shared().readTree(jwks.getContentAsString()).get("keys").get(0).get("alg").asString());
    }
}
