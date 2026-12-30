package com.zen36.identity;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.util.ArrayList;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/** Another system sends its records in its own words: mapped, saved once, refused ones wait for a person. As ImportHookApiTests in .NET. */
@TestPropertySource(properties = "zen36.licensing.enabled-modules=fin,inv")
class ImportHookApiTests extends ApiTest {

    private static final String FIELDS = "[{'field':'code','from':'ref'},{'field':'name','from':'customer.name'},{'field':'currencyCode','from':'currency','value':'KES'},"
        + "{'field':'receivableAccountCode','value':'1100'},{'field':'paymentTermsDays','from':'terms.0.days','value':'30'},{'field':'creditLimit','from':'limit'}]";

    /** "Saved 2" or "Refused 1: 1 hook.missing". */
    private static String says(Reply d) {
        var problems = new ArrayList<String>();
        d.body().path("problems").forEach(p -> problems.add(p.path("row").asInt() + " " + p.path("code").asString()));
        return d.text("status") + " " + d.body().path("rows").asInt() + (problems.isEmpty() ? "" : ": " + String.join(", ", problems));
    }

    /** Id of the app, its key. */
    private String[] app(String code, String permissions) throws Exception {
        approve("checker", "iam/roles/" + created("iam/roles", "{'code':'%s','name':'%s','permissions':[%s]}".formatted(code, code, permissions)).text("id"));
        var id = created("iam/apps", "{'code':'%s','name':'%s','roleCode':'%s','requestsPerMinute':600}".formatted(code, code, code)).text("id");
        approve("checker", "iam/apps/" + id);
        return new String[] {id, "Key " + created("iam/apps/" + id + "/keys", "{'validDays':30}").text("key")};
    }

    private static String hook(String fields, String target, boolean active) {
        return "{'name':'New customers','target':'%s','rowsAt':'data','fields':%s,'isActive':%s}".formatted(target, fields, active);
    }

    @Test
    void records_of_another_system_come_in_once_and_refused_ones_wait_for_a_person() throws Exception {
        accounts("1100 Asset");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        var shop = app("SHOP", "'fin.ar.edit','fin.ar.view','inv.setup.edit'");
        var other = app("OTHER", "'fin.ar.edit'");
        var hooks = "iam/apps/" + shop[0] + "/hooks";
        assertTrue(get("iam/import-targets").body().valueStream().map(t -> t.path("code").asString()).toList().contains("customers"));

        refused(400, "iam.hook_invalid", "maker", "POST", hooks, hook(FIELDS, "nothing", true));
        refused(400, "iam.hook_field", "maker", "POST", hooks, hook("[{'field':'code','from':'ref'}]", "customers", true));
        refused(400, "iam.hook_field", "maker", "POST", hooks, hook("[{'field':'codes','from':'ref'}]", "customers", true));
        refused(400, "iam.hook_field", "maker", "POST", hooks, hook("[{'field':'code','from':'a..b'}]", "customers", true));
        refused(422, "iam.hook_not_allowed", "maker", "POST", hooks, hook(FIELDS, "suppliers", true));

        var sample = "{'data':{'ref':' C1 ','customer':{'name':'Baraka Stores'},'limit':'1,250.50','terms':[{'days':14}]}}";
        var quoted = JsonMapper.shared().writeValueAsString(sample.replace('\'', '"'));
        var trial = expect(200, "maker", "POST", hooks + "/try", "{'target':'customers','rowsAt':'data','fields':" + FIELDS + ",'sample':" + quoted + "}");
        assertEquals(0, trial.body().path("problems").size(), trial.body().toString());
        JsonNode row = trial.body().path("rows").get(0);
        assertEquals("C1 KES 14 1250.5", row.path("code").asString() + " " + row.path("currencyCode").asString() + " " + row.path("paymentTermsDays").asInt() + " "
            + row.path("creditLimit").decimalValue().stripTrailingZeros().toPlainString());
        refused(400, "iam.hook_body", "maker", "POST", hooks + "/try", "{'target':'customers','fields':" + FIELDS + ",'sample':'hello'}");
        expect(404, "maker", "GET", "ledger/ar/customers/C1", null);

        var items = "[{'field':'code','from':'ref'},{'field':'name','from':'ref'},{'field':'unit','value':'pcs'},{'field':'inventoryAccountCode','value':'1200'},"
            + "{'field':'adjustmentAccountCode','value':'5900'},{'field':'tracksBatches','from':'fresh'}]";
        var fresh = JsonMapper.shared().writeValueAsString("[{\"ref\":\"A\",\"fresh\":true},{\"ref\":\"B\",\"fresh\":\"No\"},{\"ref\":\"C\"},{\"ref\":\"D\",\"fresh\":\"soon\"}]");
        var goods = expect(200, "maker", "POST", hooks + "/try", "{'target':'items','fields':" + items + ",'sample':" + fresh + "}").body();
        assertEquals("true false", goods.path("rows").get(0).path("tracksBatches") + " " + goods.path("rows").get(1).path("tracksBatches"));
        assertEquals("4 hook.value", goods.path("problems").get(0).path("row").asInt() + " " + goods.path("problems").get(0).path("code").asString());

        var hook = created(hooks, hook(FIELDS, "customers", true));
        var address = hook.text("address").substring("/api/v1/".length());
        var deliveries = hooks + "/" + hook.text("id") + "/deliveries";
        refused(404, "iam.hook_not_found", other[1], "POST", address, sample);
        refused(404, "iam.hook_not_found", "maker", "POST", address, sample);
        refused(400, "iam.hook_body", shop[1], "POST", address, "hello");

        assertEquals("Saved 1", says(expect(200, shop[1], "POST", address, sample)));
        var again = expect(200, shop[1], "POST", address, sample);
        assertEquals("Saved 1", says(again));
        assertEquals(1, again.body().path("tries").asInt());
        assertEquals("Baraka Stores", expect(200, shop[1], "GET", "ledger/ar/customers/C1", null).text("name"));
        assertTrue(get(deliveries + "/" + again.text("id")).body().path("body").isNull());
        refused(422, "iam.hook_not_waiting", "maker", "POST", deliveries + "/" + again.text("id") + "/retry", null);

        var two = "{'data':[{'ref':'C2','customer':{'name':'Imani'},'currency':'USD'},{'ref':'C3','customer':{},'limit':'lots','terms':{'x':1}}]}";
        assertEquals("Refused 2: 2 hook.missing, 2 hook.value", says(keyed(shop[1], address, two)));
        var usd = "{'data':[{'ref':'C2','customer':{'name':'Imani'},'currency':'USD'},{'ref':'C3','customer':{'name':'Tumaini'}}]}";
        var refused = keyed(shop[1], address, usd); // the same event, put right by the sender
        assertEquals("Refused 2: 1 ledger.currency_not_found", says(refused));
        assertEquals(2, refused.body().path("tries").asInt());
        assertEquals("Refused 0: 1 hook.rows", says(expect(200, shop[1], "POST", address, "{'other':1}")));
        assertEquals(2, get(hooks).body().get(0).path("refused").asInt());

        var one = deliveries + "/" + refused.text("id");
        assertTrue(get(one).text("body").contains("Tumaini"));
        created("ledger/currencies", "{'code':'USD','name':'US dollar','decimalPlaces':2,'isBase':false}");
        var saved = expect(200, "maker", "POST", one + "/retry", null);
        assertEquals("Saved 2 maker", says(saved) + " " + saved.text("handledBy"));
        get("ledger/ar/customers/C3");

        var waiting = get(deliveries + "?status=Refused").body();
        assertEquals(1, waiting.size());
        assertEquals("Dismissed", expect(200, "maker", "POST", deliveries + "/" + waiting.get(0).path("id").asString() + "/dismiss", null).text("status"));
        assertEquals(3, get(deliveries).body().size());

        refused(422, "iam.hook_not_allowed", "maker", "PUT", hooks + "/" + hook.text("id"), hook(FIELDS, "suppliers", true));
        expect(200, "maker", "PUT", hooks + "/" + hook.text("id"), hook(FIELDS, "customers", false));
        refused(404, "iam.hook_not_found", shop[1], "POST", address, usd);

        assertTrue(sqlRefused("UPDATE iam.import_deliveries SET status = 'Refused' WHERE status = 'Saved'"));
        assertTrue(sqlRefused("DELETE FROM iam.import_deliveries"));
        assertTrue(sqlRefused("UPDATE iam.import_hooks SET target = 'items'"));
    }

    private Reply keyed(String who, String path, String json) throws Exception { return expect(200, who + " evt-1", "POST", path, json); }
}
