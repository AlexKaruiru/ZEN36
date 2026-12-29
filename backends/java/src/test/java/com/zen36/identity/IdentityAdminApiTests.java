package com.zen36.identity;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.identity.contracts.Organisation;
import java.util.List;
import java.util.TreeSet;
import org.junit.jupiter.api.Test;

/** The .NET IdentityApiTests and DemoUsersApiTests on the Java backend, plus role changes, reset, disable and branch scope. */
class IdentityAdminApiTests extends ApiTest {

    private static final String ADMIN = "Root-pass-2026x";
    private static final String FIRST = "First-pass-2026";
    private static final String SECOND = "Second-pass-2027";

    private Reply login(String user, String password) throws Exception {
        return send(null, "POST", "iam/auth/login", "{'userName':'" + user + "','password':'" + password + "'}");
    }

    private String bearer(String user, String password) throws Exception {
        var reply = login(user, password);
        assertEquals(200, reply.status(), user + ": " + reply.body());
        return "Bearer " + reply.text("accessToken");
    }

    private static List<String> list(Reply reply, String field) {
        return reply.body().get(field).valueStream().map(n -> n.asString()).toList();
    }

    @Test
    void users_roles_scope_and_demo_users() throws Exception {
        // ---- First administrator, once.
        var boot = "{'setupToken':'%s','userName':'%s','email':'%s@example.test','displayName':'Admin','password':'" + ADMIN + "'}";
        refused(422, "iam.bootstrap_closed", null, "POST", "iam/bootstrap", boot.formatted("guess", "admin", "admin"));
        refused(400, "iam.password_weak", null, "POST", "iam/bootstrap", boot.formatted("integration-setup-token", "admin", "admin").replace(ADMIN, "short1"));
        assertEquals(List.of("ADMIN"), list(expect(201, null, "POST", "iam/bootstrap", boot.formatted("integration-setup-token", "admin", "admin")), "roles"));
        refused(422, "iam.bootstrap_closed", null, "POST", "iam/bootstrap", boot.formatted("integration-setup-token", "admin2", "admin2"));
        var admin = bearer("admin", ADMIN);
        assertTrue(list(expect(200, admin, "GET", "iam/me", null), "permissions").contains("fin.accounts.view"));

        // ---- Roles: made by one, approved by another.
        var role = expect(201, admin, "POST", "iam/roles", "{'code':'viewer1','name':'User viewer','permissions':['core.users.view']}");
        assertEquals(List.of("VIEWER1", "Pending"), List.of(role.text("code"), role.text("status")));
        var rolePath = "iam/roles/" + role.text("id");
        refused(422, "audit.maker_cannot_check", admin, "POST", rolePath + "/approve", null);
        refused(400, "iam.permissions_unknown", admin, "POST", "iam/roles", "{'code':'BAD','name':'Bad','permissions':['no.such.permission']}");
        refused(400, "iam.permissions_unknown", admin, "POST", "iam/roles", "{'code':'BAD','name':'Bad','permissions':['hr.employees.view']}"); // hr is off here
        refused(409, "iam.role_exists", admin, "POST", "iam/roles", "{'code':'VIEWER1','name':'Again','permissions':['core.users.view']}");
        var user = "{'userName':'%s','email':'%s@example.test','displayName':'Clerk','roleCodes':['VIEWER1'],'initialPassword':'" + FIRST + "'}";
        refused(404, "iam.role_not_found", admin, "POST", "iam/users", user.formatted("clerk", "clerk")); // role not approved yet
        assertEquals(List.of("core.users.view"), list(expect(200, "officer", "POST", rolePath + "/approve", null), "permissions"));

        // ---- Users: no sign-in before approval, then a forced password change.
        var clerk = expect(201, admin, "POST", "iam/users", user.formatted("Clerk", "Clerk"));
        assertEquals(List.of("VIEWER1"), list(clerk, "proposedRoles"));
        refused(409, "iam.user_exists", admin, "POST", "iam/users", user.formatted("other", "clerk"));
        var clerkPath = "iam/users/" + clerk.text("id");
        assertEquals("iam.account_inactive", login("clerk", FIRST).code());
        expect(200, "officer", "POST", clerkPath + "/approve", "{'remarks':'ok'}");
        var first = login("clerk", FIRST);
        assertTrue(first.body().get("mustChangePassword").asBoolean());
        var forced = "Bearer " + first.text("accessToken");
        expect(403, forced, "GET", "iam/users", null); // no permissions until the password is changed
        expect(204, forced, "POST", "iam/auth/change-password", "{'currentPassword':'" + FIRST + "','newPassword':'" + SECOND + "'}");
        var token = bearer("clerk", SECOND);
        expect(200, token, "GET", "iam/users", null);
        for (var path : List.of("iam/roles", "ledger/accounts", "ledger/ar/invoices", "ledger/reports/trial-balance", "ledger/bank/accounts", "ledger/budgets")) {
            expect(403, token, "GET", path, null);
        }

        // ---- A role change keeps the old set in force until approved; whoever edits last cannot approve.
        expect(200, admin, "POST", rolePath + "/permissions", "{'permissions':['core.users.view','core.roles.view']}");
        var edited = expect(200, "officer", "POST", rolePath + "/permissions", "{'permissions':['core.users.view','core.org.view']}");
        assertEquals(List.of(List.of("core.users.view"), List.of("core.org.view", "core.users.view")), List.of(list(edited, "permissions"), list(edited, "proposedPermissions")));
        refused(422, "audit.maker_cannot_check", "officer", "POST", rolePath + "/approve", null);
        assertEquals(List.of("core.org.view", "core.users.view"), list(expect(200, admin, "POST", rolePath + "/approve", null), "permissions"));
        expect(200, admin, "POST", rolePath + "/permissions", "{'permissions':['*']}");
        assertEquals(List.of(), list(expect(200, "officer", "POST", rolePath + "/reject", null), "proposedPermissions"));
        expect(200, admin, "POST", clerkPath + "/roles", "{'roleCodes':['VIEWER1','ADMIN']}");
        refused(422, "iam.cannot_approve_self", "clerk", "POST", clerkPath + "/approve", null);
        assertEquals(List.of("ADMIN", "VIEWER1"), list(expect(200, "officer", "POST", clerkPath + "/approve", null), "roles"));

        // ---- Someone else changing the user in between does not free the maker to approve.
        expect(200, admin, "POST", clerkPath + "/roles", "{'roleCodes':['ADMIN','VIEWER1']}");
        expect(200, "officer", "POST", clerkPath + "/disable", null);
        expect(200, "officer", "POST", clerkPath + "/enable", null);
        refused(422, "audit.maker_cannot_check", admin, "POST", clerkPath + "/approve", null);
        refused(422, "audit.maker_cannot_check", "officer", "POST", clerkPath + "/approve", null);
        expect(200, "manager", "POST", clerkPath + "/approve", null);

        // ---- Lockout, unlock, reset, disable, sessions.
        for (var i = 0; i < 3; i++) {
            expect(401, null, "POST", "iam/auth/login", "{'userName':'clerk','password':'Wrong-password-1'}");
        }
        assertTrue(expect(200, admin, "GET", clerkPath, null).body().get("isLocked").asBoolean());
        refused(422, "iam.cannot_approve_self", "clerk", "POST", clerkPath + "/unlock", null);
        expect(200, admin, "POST", clerkPath + "/unlock", null);
        var session = login("clerk", SECOND).text("refreshToken");
        refused(400, "iam.password_reused", admin, "POST", clerkPath + "/reset-password", "{'temporaryPassword':'" + SECOND + "'}");
        expect(200, admin, "POST", clerkPath + "/reset-password", "{'temporaryPassword':'Third-pass-2028'}");
        expect(401, null, "POST", "iam/auth/refresh", "{'refreshToken':'" + session + "'}");
        assertTrue(login("clerk", "Third-pass-2028").body().get("mustChangePassword").asBoolean());
        expect(200, admin, "POST", clerkPath + "/disable", null);
        assertEquals("iam.account_inactive", login("clerk", "Third-pass-2028").code());
        expect(200, admin, "POST", clerkPath + "/enable", null);
        refused(400, "iam.text_invalid", admin, "POST", clerkPath + "/lock", "{'reason':' '}");
        expect(200, admin, "POST", clerkPath + "/lock", "{'reason':'On leave'}");
        expect(200, admin, "POST", clerkPath + "/unlock", null);
        assertTrue(expect(200, admin, "POST", clerkPath + "/password-never-expires", "{'neverExpires':true}").body().get("passwordNeverExpires").asBoolean());
        expect(200, admin, "POST", clerkPath + "/revoke-sessions", null);

        organisation(admin, clerkPath);
        var kinds = new TreeSet<String>();
        expect(200, admin, "GET", "iam/security-events", null).body().forEach(e -> kinds.add(e.get("kind").asString()));
        assertTrue(kinds.containsAll(List.of("Bootstrap", "LoginSucceeded", "LoginFailed", "LockedOut", "Locked", "Unlocked", "PasswordChanged", "PasswordReset", "SessionsRevoked",
            "PasswordExpiryChanged", "ScopeChanged", "Enabled")), kinds.toString());
        assertTrue(expect(200, admin, "GET", "iam/security-events?from=2020-01-01T00:00:00Z&to=2099-01-01T00:00:00Z", null).body().size() > 10);
        assertEquals(0, expect(200, admin, "GET", "iam/security-events?from=2099-01-01T00:00:00Z", null).body().size());

        // ---- The audit log: whole rows on create, only what changed on update; passwords never in it.
        assertEquals("clerk", scalar("SELECT new_values->>'UserName' FROM iam.audit_log WHERE entity_type = 'AppUser' AND action = 'Created' AND entity_id = '" + clerk.text("id") + "'"));
        assertEquals("true", scalar("SELECT new_values->>'IsDisabled' FROM iam.audit_log WHERE entity_type = 'AppUser' AND action = 'Modified' AND new_values ? 'IsDisabled'"
            + " ORDER BY changed_at LIMIT 1"));
        assertEquals("0", scalar("SELECT count(*) FROM iam.audit_log WHERE entity_type = 'UserCredential' OR new_values::text LIKE '%pbkdf2%'"));
        for (var sql : List.of("UPDATE iam.users SET user_name = 'boss' WHERE user_name = 'clerk'", "DELETE FROM iam.users WHERE user_name = 'clerk'",
            "UPDATE iam.roles SET code = 'ROOT' WHERE code = 'VIEWER1'", "DELETE FROM iam.security_events", "DELETE FROM iam.password_history")) {
            assertTrue(sqlRefused(sql), sql);
        }
        demoUsers();
    }

    private void organisation(String admin, String clerkPath) throws Exception {
        var unit = "{'code':'%s','name':'%s','kind':'%s','parentCode':%s}";
        var company = expect(201, admin, "POST", "iam/org-units", unit.formatted("hq", "Head office", "Company", "null"));
        assertEquals("HQ", company.text("code"));
        refused(422, "iam.one_company", admin, "POST", "iam/org-units", unit.formatted("HQ2", "Second", "Company", "null"));
        refused(400, "iam.org_unit_invalid", admin, "POST", "iam/org-units", unit.formatted("B0", "Orphan", "Branch", "null"));
        var branch = expect(201, admin, "POST", "iam/org-units", unit.formatted("NRB", "Nairobi", "Branch", "'hq'")).text("id");
        expect(201, admin, "POST", "iam/org-units", unit.formatted("NRB-FIN", "Finance", "Department", "'NRB'"));
        expect(201, admin, "POST", "iam/org-units", unit.formatted("MSA", "Mombasa", "Branch", "'HQ'"));
        refused(409, "iam.org_unit_exists", admin, "POST", "iam/org-units", unit.formatted("msa", "Again", "Branch", "'HQ'"));
        refused(422, "iam.org_unit_has_children", admin, "POST", "iam/org-units/" + branch + "/active", "{'isActive':false}");
        assertEquals("Nairobi CBD", expect(200, admin, "POST", "iam/org-units/" + branch + "/rename", "{'name':'Nairobi CBD'}").text("name"));

        refused(400, "iam.org_units_unknown", admin, "POST", clerkPath + "/scope", "{'unitCodes':['KSM']}");
        refused(422, "iam.cannot_approve_self", "clerk", "POST", clerkPath + "/scope", "{'unitCodes':[]}");
        for (var i = 0; i < 2; i++) { // giving the same unit again must not clash with the old row
            var scope = expect(200, admin, "POST", clerkPath + "/scope", "{'unitCodes':['nrb']}");
            assertEquals(List.of(List.of("NRB"), List.of("NRB", "NRB-FIN")), List.of(list(scope, "assigned"), list(scope, "effective")));
        }
        var changed = "Bearer " + login("clerk", "Third-pass-2028").text("accessToken");
        assertEquals(List.of("NRB", "NRB-FIN"), list(expect(200, changed, "GET", "iam/me", null), "orgUnits"));
        var claims = new String(java.util.Base64.getUrlDecoder().decode(changed.split("\\.")[1]), java.nio.charset.StandardCharsets.UTF_8);
        assertTrue(claims.contains("\"org_unit\":[\"NRB\",\"NRB-FIN\"]"), claims);
        assertTrue(expect(200, admin, "GET", "iam/me", null).body().get("orgUnits").isNull()); // no rows = every unit
        assertEquals(List.of("HQ", "MSA", "NRB", "NRB-FIN"), context.getBean(Organisation.class).withDescendants("HQ"));
    }

    private void demoUsers() throws Exception {
        var seeder = context.getBean(DemoUserSeeder.class);
        assertEquals(20, seeder.seed("123456").size()); // 21 levels; "admin" exists already
        assertEquals(List.of(), seeder.seed("123456"));
        var accountant = bearer("accountant", "123456");
        expect(200, accountant, "GET", "ledger/accounts", null);
        expect(403, accountant, "POST", "ledger/posting-rules/x/approve", null);
        expect(403, bearer("cashier", "123456"), "GET", "ledger/accounts", null);
        var approver = bearer("approver", "123456");
        expect(200, approver, "GET", "ledger/ar/invoices", null);
        expect(403, approver, "POST", "ledger/accounts", "{'code':'1000','name':'Cash','type':'Asset'}");
        expect(403, bearer("viewer", "123456"), "GET", "iam/security-events", null);
        assertNotEquals("0", scalar("SELECT count(*) FROM iam.users WHERE email LIKE '%@demo.zen36.test'"));
    }
}
