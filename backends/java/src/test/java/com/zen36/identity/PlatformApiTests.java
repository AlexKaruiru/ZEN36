package com.zen36.identity;

import static org.junit.jupiter.api.Assertions.assertArrayEquals;
import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.identity.application.MailService;
import com.zen36.identity.application.NotificationDispatcher;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.security.SecurityWeb;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.springframework.mock.web.MockMultipartFile;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import org.springframework.test.web.servlet.request.MockMvcRequestBuilders;
import org.springframework.test.web.servlet.setup.MockMvcBuilders;
import tools.jackson.databind.JsonNode;

/** Company details, settings that apply without a restart, what waits for approval, notifications and mail: as in .NET. */
class PlatformApiTests extends ApiTest {

    private static final String PNG = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUg==";
    private static final byte[] PDF = "%PDF-1.4 test".getBytes(StandardCharsets.US_ASCII);

    @TempDir
    static Path folder;

    @DynamicPropertySource
    static void mail(DynamicPropertyRegistry registry) {
        registry.add("zen36.mail.from", () -> "erp@zen36.example.com");
        registry.add("zen36.mail.pickup-folder", () -> folder.toString());
        registry.add("zen36.notifications.app-url", () -> "https://erp.example.com/");
        registry.add("zen36.approvals.modules.fin.records.tax_code", () -> "true");
    }

    private Reply ok(String who, String method, String path, String json) throws Exception { return expect(200, who, method, path, json); }

    private String signIn(String user) throws Exception {
        return "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'" + user + "','password':'123456'}").text("accessToken");
    }

    private static List<String> texts(JsonNode rows, String field) { return rows.valueStream().map(r -> r.path(field).asString()).toList(); }

    private void background(Runnable step) {
        CurrentUser.runAs("system:test", () -> {
            step.run();
            return null;
        });
    }

    @Test
    void the_shared_parts_work() throws Exception {
        menuAndCompany();
        context.getBean(DemoUserSeeder.class).seed("123456");
        settings();
        waitingAndNotifications();
        mailToFolder();
    }

    private void menuAndCompany() throws Exception {
        var modules = ok("maker", "GET", "system/modules", null).body();
        assertEquals(List.of("fin", "core"), texts(modules, "code")); // core last
        assertTrue(modules.get(0).get("screens").isNull());

        assertNull(ok("maker", "GET", "iam/company", null).text("name"));
        refused(422, "iam.no_company", "maker", "PUT", "iam/company", "{'phone':'1'}");
        expect(201, "maker", "POST", "iam/org-units", "{'code':'ACME','name':'Acme Ltd','kind':'Company'}");
        refused(400, "iam.company_invalid", "maker", "PUT", "iam/company", "{'taxPin':'P 1'}");
        refused(400, "iam.company_invalid", "maker", "PUT", "iam/company", "{'logo':'data:image/png;base64,AAAAAAAA'}");
        var set = ok("maker", "PUT", "iam/company", "{'phone':' 0700 ','taxPin':'p051234567x','email':'info@acme.example.com','logo':'" + PNG + "','paymentDetails':'Paybill 1'}");
        assertEquals(List.of("Acme Ltd", "0700", "P051234567X", PNG), List.of(set.text("name"), set.text("phone"), set.text("taxPin"), set.text("logo")));
        assertNull(ok("maker", "PUT", "iam/company", "{'phone':'0711'}").text("taxPin")); // replaces everything
        assertEquals("0711", ok("other", "GET", "iam/company", null).text("phone"));
        refused(400, "iam.company_invalid", "maker", "PUT", "iam/company", "{'colour':'#12345g'}");
        ok("maker", "PUT", "iam/company", "{'phone':'0711','colour':' #7B4B2A '}");
        assertEquals("{\"name\":\"Acme Ltd\",\"logo\":null,\"colour\":\"#7b4b2a\"}", expect(200, null, "GET", "iam/brand", null).body().toString());
    }

    private JsonNode setting(String key) throws Exception {
        return ok("maker", "GET", "iam/settings", null).body().get("settings").valueStream().filter(s -> s.get("key").asString().equals(key)).findFirst().orElseThrow();
    }

    private void settings() throws Exception {
        accounts("2200 Liability", "3100 Equity", "4000 Income");
        assertEquals("true", ok("maker", "GET", "iam/settings", null).body().get("needsApproval").asString());
        assertEquals("7000", setting("Ledger:RealizedFxAccountCode").get("fileValue").asString());
        refused(400, "iam.settings_empty", "maker", "PUT", "iam/settings", "{'changes':[]}");
        refused(400, "iam.setting_unknown", "maker", "PUT", "iam/settings", "{'changes':[{'key':'Iam:BootstrapToken','value':'x'}]}");
        refused(400, "iam.setting_invalid", "maker", "PUT", "iam/settings", "{'changes':[{'key':'Iam:PasswordMinLength','value':'7'}]}");
        refused(400, "iam.setting_invalid", "maker", "PUT", "iam/settings", "{'changes':[{'key':'Ledger:RetainedEarningsAccountCode','value':'4000'}]}"); // not Equity

        // A change waits for a second person; only then it applies, without a restart.
        ok("maker", "PUT", "iam/settings", "{'changes':[{'key':'Iam:PasswordMinLength','value':'12'},{'key':'Ledger:RetainedEarningsAccountCode','value':'3100'}]}");
        var waiting = setting("Iam:PasswordMinLength");
        assertEquals(List.of("10", "12"), List.of(waiting.get("value").asString(), waiting.get("waiting").get("newValue").asString()));
        var id = waiting.get("waiting").get("id").asString();
        refused(422, "audit.maker_cannot_check", "maker", "POST", "iam/settings/changes/" + id + "/approve", null);
        ok("checker", "POST", "iam/settings/changes/" + id + "/approve", null);
        assertEquals("12", setting("Iam:PasswordMinLength").get("value").asString());
        assertTrue(expect(400, "maker", "POST", "iam/users", "{'userName':'ann','email':'ann@x.example.com','displayName':'Ann','roleCodes':['VIEWER'],'initialPassword':'abcdefgh123'}")
            .text("detail").contains("12"));
        // Entering what applies already takes the waiting one back.
        ok("maker", "PUT", "iam/settings", "{'changes':[{'key':'Ledger:RetainedEarningsAccountCode','value':null}]}");
        assertTrue(setting("Ledger:RetainedEarningsAccountCode").get("waiting").isNull());

        // Approval switched off for tax codes, and on again: "_" in the record's name is no obstacle.
        var approval = "Approvals:Modules:fin:Records:tax_code";
        change(approval, "'false'");
        expect(201, "maker", "POST", "ledger/tax-codes", "{'code':'T1','name':'Tax','rate':16,'outputAccountCode':'2200','inputAccountCode':'2200'}");
        assertEquals("Approved", ok("maker", "GET", "ledger/tax-codes/T1", null).text("status"));
        change(approval, "null");
        expect(201, "maker", "POST", "ledger/tax-codes", "{'code':'T2','name':'Tax','rate':8,'outputAccountCode':'2200','inputAccountCode':'2200'}");
        assertEquals("Pending", ok("maker", "GET", "ledger/tax-codes/T2", null).text("status"));
        assertEquals(2, ok("maker", "GET", "iam/settings/changes?key=" + approval, null).body().size());
        assertTrue(sqlRefused("UPDATE iam.setting_changes SET new_value = 'x' WHERE status = 'Approved'"));
    }

    private void change(String key, String value) throws Exception {
        ok("maker", "PUT", "iam/settings", "{'changes':[{'key':'" + key + "','value':" + value + "}]}");
        ok("checker", "POST", "iam/settings/changes/" + setting(key).get("waiting").get("id").asString() + "/approve", null);
    }

    private void waitingAndNotifications() throws Exception {
        var dispatcher = context.getBean(NotificationDispatcher.class);
        background(dispatcher::tellChanges); // the first time: from now on
        expect(201, "maker", "POST", "ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        expect(201, "maker", "POST", "ledger/accounts", "{'code':'1100','name':'Debtors','type':'Asset'}");
        var accountant = signIn("accountant");
        var approver = signIn("approver");
        expect(201, accountant, "POST", "ledger/ar/customers", "{'code':'C1','name':'Acme','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':30}");
        var note = expect(201, accountant, "POST", "ledger/ar/credit-notes",
            "{'partyCode':'C1','date':'2026-12-12','description':'Goodwill','lines':[{'description':'Goodwill','accountCode':'4000','quantity':1,'unitPrice':50}]}");

        // The list: for whoever may decide, and for whoever entered it.
        var mine = ok(accountant, "GET", "iam/approvals?mine=true", null).body();
        assertEquals(List.of("fin.ar_credit_note"), texts(mine, "recordType"));
        assertEquals(List.of("Acme", "KES", "accountant", "/ledger/receivables/credit-notes/" + note.text("id")),
            List.of(mine.get(0).get("about").asString(), mine.get(0).get("currencyCode").asString(), mine.get(0).get("maker").asString(), mine.get(0).get("path").asString()));
        assertEquals(0, ok(accountant, "GET", "iam/approvals", null).body().size());
        assertEquals(List.of("fin.tax_code", "fin.ar_credit_note"), texts(ok(approver, "GET", "iam/approvals", null).body(), "recordType")); // the longest waiting first

        // Told once, to the approver only, and by mail when they chose so. The audit log has the name .NET uses.
        assertEquals("ArCreditNote", scalar("SELECT entity_type FROM ledger.audit_log WHERE entity_id = '" + note.text("id") + "'"));
        ok(approver, "PUT", "iam/notifications/preferences", "{'approvals':'AppAndMail','decisions':'App','reminders':'App','tickets':'Off'}");
        refused(400, "iam.notification_delivery", approver, "PUT", "iam/notifications/preferences", "{'approvals':'App'}");
        background(dispatcher::tellChanges);
        background(dispatcher::tellChanges);
        var told = ok(approver, "GET", "iam/notifications?unread=true", null).body().valueStream().filter(n -> n.get("recordType").asString().equals("fin.ar_credit_note")).toList();
        assertEquals(1, told.size());
        assertEquals(List.of("waiting", "CN-000001", "accountant"), List.of(told.getFirst().get("kind").asString(), told.getFirst().get("number").asString(), told.getFirst().get("actor").asString()));
        assertEquals("0", ok(accountant, "GET", "iam/notifications/count", null).body().get("unread").asString());

        ok(approver, "POST", "ledger/ar/credit-notes/" + note.text("id") + "/approve", "{'remarks':'Fine'}");
        background(dispatcher::mail);
        background(dispatcher::tellChanges);
        assertTrue(ok(approver, "GET", "iam/notifications?unread=true", null).body().valueStream().noneMatch(n -> n.get("recordType").asString().equals("fin.ar_credit_note"))); // closed
        var decided = ok(accountant, "GET", "iam/notifications", null).body();
        assertEquals(List.of("approved", "Fine", "approver"), List.of(decided.get(0).get("kind").asString(), decided.get(0).get("remarks").asString(), decided.get(0).get("actor").asString()));
        assertEquals("0", ok(accountant, "POST", "iam/notifications/read", "{'ids':['" + decided.get(0).get("id").asString() + "']}").body().get("unread").asString());
        background(dispatcher::tellReminders); // nothing in these two modules has a date to watch
    }

    private void mailToFolder() throws Exception {
        var accountant = signIn("accountant");
        assertEquals("true", ok(accountant, "GET", "iam/mail/setup", null).body().get("toFolder").asString());
        var mvc = MockMvcBuilders.webAppContextSetup(context).addFilters(context.getBean(SecurityWeb.SignInFilter.class)).build();
        for (var bad : List.of("not an address", "a@b.example.com")) { // the second has no PDF
            var refused = mvc.perform(MockMvcRequestBuilders.multipart("/api/v1/iam/mail").file(new MockMultipartFile("file", "x.pdf", "application/pdf", "hello".getBytes()))
                .param("to", bad).param("subject", "s").param("body", "b").header("Authorization", accountant)).andReturn().getResponse();
            assertEquals(400, refused.getStatus());
        }
        var sent = mvc.perform(MockMvcRequestBuilders.multipart("/api/v1/iam/mail").file(new MockMultipartFile("file", "Invoice 1/é.pdf", "application/pdf", PDF))
            .param("to", "ann@c1.example.com; bob@c1.example.com").param("subject", "Invoice für Zoë").param("body", "Habari").param("reference", "INV-1")
            .header("Authorization", accountant)).andReturn().getResponse();
        assertEquals(201, sent.getStatus(), sent.getContentAsString());

        var mail = context.getBean(MailService.class);
        background(() -> {
            for (var id = mail.claim(); id != null; id = mail.claim()) {
                mail.sendClaimed(id);
            }
        });
        var list = ok(accountant, "GET", "iam/mail?reference=INV-1", null).body();
        assertEquals(List.of("Sent", "ann@c1.example.com, bob@c1.example.com", "Invoice 1é.pdf"),
            List.of(list.get(0).get("status").asString(), list.get(0).get("to").asString(), list.get(0).get("fileName").asString()));
        var id = list.get(0).get("id").asString();
        var eml = Files.readString(folder.resolve(id + ".eml"));
        assertTrue(eml.contains("Reply-To: accountant@") && eml.contains("From: Acme Ltd <erp@zen36.example.com>") && eml.contains("Subject: =?utf-8?B?"), eml);
        var file = mvc.perform(MockMvcRequestBuilders.get("/api/v1/iam/mail/" + id + "/file").header("Authorization", accountant)).andReturn().getResponse();
        assertArrayEquals(PDF, file.getContentAsByteArray());
        refused(409, "iam.mail_not_failed", accountant, "POST", "iam/mail/" + id + "/retry", null);
        // The notice to the approver went out too, and is not the accountant's to see.
        assertEquals("1", scalar("SELECT count(*) FROM iam.mail_messages WHERE file IS NULL AND status = 'Sent' AND body LIKE '%https://erp.example.com/ledger/%'"));
        assertEquals(1, ok(accountant, "GET", "iam/mail", null).body().size());
        assertTrue(sqlRefused("UPDATE iam.mail_messages SET subject = 'x'"));
    }
}
