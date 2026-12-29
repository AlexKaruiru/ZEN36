package com.zen36.identity;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.domain.ConnectedApp;
import com.zen36.identity.domain.Role;
import java.util.List;
import org.junit.jupiter.api.Test;

/** Outside systems with a key, as ConnectedAppApiTests in .NET. */
class ConnectedAppApiTests extends ApiTest {

    private void role(String code, String permissions) throws Exception {
        var role = created("iam/roles", "{'code':'%s','name':'%s','permissions':[%s]}".formatted(code, code, permissions));
        approve("checker", "iam/roles/" + role.text("id"));
    }

    private static String app(String code, String role, int limit, String addresses) {
        return "{'code':'%s','name':'Web shop','contact':'shop@example.com','roleCode':'%s','requestsPerMinute':%d,'allowedAddresses':[%s]}".formatted(code, role, limit, addresses);
    }

    @Test
    void anAppCallsWithItsKeyAndNothingMore() throws Exception {
        role("SHOP", "'fin.accounts.view','fin.accounts.edit','fin.setup.approve','core.users.view'");
        role("ALL", "'*'");
        refused(404, "iam.role_not_found", "maker", "POST", "iam/apps", app("SHOP", "NOPE", 5, ""));
        refused(400, "iam.app_role_too_wide", "maker", "POST", "iam/apps", app("SHOP", "ALL", 5, ""));
        refused(400, "iam.app_invalid", "maker", "POST", "iam/apps", app("SHOP", "SHOP", 0, ""));
        refused(400, "iam.app_address_invalid", "maker", "POST", "iam/apps", app("SHOP", "SHOP", 5, "'10.0.0'"));
        refused(400, "iam.app_address_invalid", "maker", "POST", "iam/apps", app("SHOP", "SHOP", 5, "'10.0.0.0/64'"));

        var app = created("iam/apps", app("shop", "shop", 100, ""));
        var one = "iam/apps/" + app.text("id");
        assertEquals("app:shop", app.text("signsAs"));
        assertTrue(app.body().path("permissionsLeftOut").toString().contains("fin.setup.approve"));
        refused(409, "iam.app_exists", "maker", "POST", "iam/apps", app("SHOP", "SHOP", 5, ""));

        refused(422, "iam.app_not_approved", "maker", "POST", one + "/keys", "{'validDays':90}");
        expect(422, "maker", "POST", one + "/approve", null);
        approve("checker", one);
        refused(400, "iam.app_key_days", "maker", "POST", one + "/keys", "{'validDays':0}");
        var key = created(one + "/keys", "{'validDays':90}").text("key");
        var shop = "Key " + key;

        // What the role says, recorded under the app's name; never approving or managing users.
        expect(201, shop, "POST", "ledger/accounts", "{'code':'1990','name':'Shop clearing','type':'Asset'}");
        assertEquals("app:shop", scalar("SELECT created_by FROM ledger.accounts WHERE code = '1990'"));
        expect(403, shop, "GET", "iam/users", null);
        expect(403, shop, "GET", "iam/apps", null);
        refused(401, "iam.app_key_invalid", shop.substring(0, shop.length() - 1) + (shop.endsWith("0") ? "1" : "0"), "GET", "ledger/accounts", null);
        refused(401, "iam.app_key_invalid", "Key hello", "GET", "ledger/accounts", null);

        // A second key works beside the first; a third does not come before one is withdrawn.
        var second = created(one + "/keys", "{'validDays':30}");
        refused(422, "iam.app_too_many_keys", "maker", "POST", one + "/keys", "{'validDays':30}");
        var keys = second.body().path("app").path("keys");
        assertEquals(2, keys.size());
        assertFalse(keys.get(1).path("lastUsedAt").isNull());
        assertFalse(second.body().path("app").toString().contains(key));
        expect(200, "maker", "POST", one + "/keys/" + keys.get(1).path("id").asString() + "/revoke", null);
        refused(401, "iam.app_key_invalid", shop, "GET", "ledger/accounts", null);
        shop = "Key " + second.text("key");
        expect(200, shop, "GET", "ledger/accounts", null);

        // Switched off and on, addresses (tests call from 127.0.0.1), then a limit of one a minute.
        expect(200, "maker", "POST", one + "/active", "{'isActive':false}");
        refused(401, "iam.app_key_invalid", shop, "GET", "ledger/accounts", null);
        expect(200, "maker", "POST", one + "/active", "{'isActive':true}");
        expect(200, "maker", "PUT", one, "{'name':'Web shop','requestsPerMinute':100,'allowedAddresses':['41.90.1.7','10.0.0.0/8']}");
        refused(403, "iam.app_address", shop, "GET", "ledger/accounts", null);
        expect(200, "maker", "PUT", one, "{'name':'Web shop','requestsPerMinute':100,'allowedAddresses':['127.0.0.0/8']}");
        expect(200, shop, "GET", "ledger/accounts", null);
        expect(200, "maker", "PUT", one, "{'name':'Web shop','requestsPerMinute':1}");
        send(shop, "GET", "ledger/accounts", null);
        send(shop, "GET", "ledger/accounts", null); // a new minute may begin in between
        refused(429, "iam.app_too_many", shop, "GET", "ledger/accounts", null);

        var events = get("iam/security-events").body().toString();
        assertTrue(List.of("AppKeyCreated", "AppKeyRevoked", "AppRefused").stream().allMatch(events::contains));

        assertTrue(sqlRefused("UPDATE iam.app_keys SET expires_at = now() + interval '9 years'"));
        assertTrue(sqlRefused("UPDATE iam.app_keys SET revoked_at = NULL WHERE revoked_at IS NOT NULL"));
        assertTrue(sqlRefused("DELETE FROM iam.app_keys"));
        assertTrue(sqlRefused("UPDATE iam.connected_apps SET role_id = (SELECT id FROM iam.roles WHERE code = 'ALL')"));
    }

    @Test
    void addressesAndRanges() {
        var role = Role.create("R1", "R", List.of("fin.accounts.view"));
        var app = ConnectedApp.create("A1", "A", null, role, 1, List.of("41.90.1.7", "10.0.0.0/8", "2001:db8::/32"));
        for (var good : List.of("41.90.1.7", "10.255.1.2", "2001:db8::5")) {
            assertTrue(app.mayCallFrom(good), good);
        }
        for (var bad : List.of("41.90.1.8", "11.0.0.1", "2001:db9::5", "somewhere")) {
            assertFalse(app.mayCallFrom(bad), bad);
        }
        assertFalse(app.mayCallFrom(null));
    }
}
