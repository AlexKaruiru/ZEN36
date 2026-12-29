package com.zen36.banking;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.infrastructure.settings.SettingOverrides;
import com.zen36.sharedkernel.BusinessTime;
import java.time.LocalDate;
import java.util.List;
import java.util.Map;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of staff changes flowing to core banking and its GL posting on the Java backend, and what .NET's own test leaves out: movers, manual requests, rejecting, retrying. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,hr,bnk", "zen36.banking.gateway.mode=Simulate", "zen36.banking.default-core-branch=001"})
class BankingApiTests extends ApiTest {

    private static final String REQUESTS = "bnk/access/requests";
    private static final String SYNC = "bnk/access/sync";
    private static final LocalDate TODAY = BusinessTime.today();

    private Reply saved(String who, String method, String path, String json) throws Exception { return expect(200, who, method, path, json); }

    private void employee(String code, String name, String department, String job, LocalDate hired, LocalDate left) throws Exception {
        created("hr/employees", "{'code':'" + code + "','name':'" + name + "','department':" + (department == null ? "null" : "'" + department + "'") + ",'jobTitle':'" + job + "','hireDate':'" + hired
            + "','exitDate':" + (left == null ? "null" : "'" + left + "'") + ",'basicSalary':50000}");
    }

    private static List<String> found(Reply sync, String list) {
        return sync.body().path(list).valueStream().map(r -> r.path("staffCode").asString() + (r.has("kind") ? " " + r.path("kind").asString() + " " + r.path("status").asString() : "")).sorted().toList();
    }

    private boolean waits(String who, String number) throws Exception { return get(who, "iam/approvals").contains(number); }

    private List<String> get(String who, String path) throws Exception { return saved(who, "GET", path, null).body().valueStream().map(w -> w.path("number").asString()).toList(); }

    private static String gl(LocalDate day, String debit, String credit) {
        return "{'businessDate':'" + day + "','lines':[{'coreAccount':'10001','debit':" + debit + ",'credit':0,'name':'Cash'},{'coreAccount':'40001','debit':0,'credit':" + credit + ",'name':'Fees'}]}";
    }

    @Test
    void staffChangesFlowToCoreBankingAndTheCoreGlPosts() throws Exception {
        accounts("1010 Asset", "4000 Income");
        saved("maker", "PUT", "bnk/maps/roles", "{'jobTitle':'Teller','roles':['teller','ENQUIRY','TELLER'],'department':null}");
        employee("E1", "New Teller", "Operations", "Teller", TODAY.minusDays(20), null);
        employee("E2", "Leaving Teller", null, "Teller", TODAY.minusYears(2), TODAY.minusDays(3));
        employee("E3", "Gardener", null, "Gardener", TODAY.minusYears(1), null);
        created("bnk/access/users", "{'staffCode':'E2','name':'Leaving Teller','coreUserId':'U200','coreBranchCode':'001','roles':['TELLER','ENQUIRY']}");
        refused(409, "bnk.exists", "maker", "POST", "bnk/access/users", "{'staffCode':'e2','name':'Leaving Teller','coreUserId':'U201','coreBranchCode':'001','roles':['TELLER']}");

        var sync = saved("maker", "POST", SYNC, null);
        assertEquals(List.of("E1 Create PendingApproval", "E2 Disable Approved"), found(sync, "raised"), "leavers are cut off at once");
        assertEquals(List.of("E3"), found(sync, "skipped"), "no roles for a gardener");
        assertEquals(List.of(), found(saved("maker", "POST", SYNC, null), "raised"), "nothing new");

        var create = sync.body().path("raised").valueStream().filter(r -> r.path("kind").asString().equals("Create")).findFirst().orElseThrow();
        assertEquals("001", create.path("coreBranchCode").asString());
        assertEquals("[\"ENQUIRY\",\"TELLER\"]", create.path("roles").toString());
        var number = create.path("number").asString();
        assertTrue(waits("checker", number) && !waits("maker", number));
        refused(403, "bnk.same_person", "maker", "POST", REQUESTS + "/" + number + "/approve", null);
        saved("checker", "POST", REQUESTS + "/" + number + "/approve", null);
        refused(422, "bnk.request_state", "checker", "POST", REQUESTS + "/" + number + "/approve", null);

        var sent = saved("maker", "POST", "bnk/access/process", null);
        assertEquals("2 0", sent.text("done") + " " + sent.text("failed"));
        assertEquals("Disable", sent.body().path("requests").path(0).path("kind").asString(), "disables go first");
        assertEquals("E1 SIM-E1 Active,E2 U200 Disabled", scalar("select string_agg(staff_code || ' ' || core_user_id || ' ' || case status when 1 then 'Active' else 'Disabled' end, ',' order by staff_code) from bnk.core_users"));
        assertEquals(1, saved("maker", "GET", "bnk/access/users?status=Disabled", null).body().size());

        byHand();
        gl();

        assertTrue(sqlRefused("DELETE FROM bnk.access_requests"));
        assertTrue(sqlRefused("UPDATE bnk.access_requests SET roles = 'ADMIN'"));
        assertTrue(sqlRefused("DELETE FROM bnk.core_users"));
        assertTrue(sqlRefused("UPDATE bnk.gl_lines SET debit = 1"));
        assertTrue(sqlRefused("DELETE FROM bnk.gl_lines"));
        assertTrue(sqlRefused("DELETE FROM bnk.gl_batches"));
    }

    /** A mover through HR, a request by hand, one rejected, and one that fails until the link is on again. */
    private void byHand() throws Exception {
        saved("maker", "PUT", "bnk/maps/roles", "{'jobTitle':'TELLER','department':'operations','roles':['HEADTELLER']}");
        var moved = saved("maker", "POST", SYNC, null).body().path("raised").path(0);
        assertEquals("Change Mover HEADTELLER", moved.path("kind").asString() + " " + moved.path("reason").asString() + " " + moved.path("roles").path(0).asString());
        refused(422, "bnk.open_request", "maker", "POST", REQUESTS, "{'staffCode':'E1','kind':'Disable'}");
        var path = REQUESTS + "/" + moved.path("number").asString();
        refused(400, "bnk.invalid", "checker", "POST", path + "/reject", "{'reason':''}");
        assertEquals("Rejected", saved("checker", "POST", path + "/reject", "{'reason':'Not yet trained'}").text("status"));
        refused(422, "bnk.kind", "maker", "POST", REQUESTS, "{'staffCode':'E1','kind':'Create'}");
        refused(422, "bnk.not_active", "maker", "POST", REQUESTS, "{'staffCode':'E2','kind':'Enable'}");
        refused(422, "bnk.unmapped", "maker", "POST", REQUESTS, "{'staffCode':'E3','kind':'Create'}");

        var disable = expect(201, "maker", "POST", REQUESTS, "{'staffCode':'E1','kind':'Disable','note':'Suspended'}");
        assertEquals("Approved", disable.text("status"));
        context.getBean(SettingOverrides.class).replace(Map.of("Banking:Gateway:Mode", "Off"));
        refused(422, "bnk.gateway_off", "maker", "POST", "bnk/access/process", null);
        assertEquals("Approved", saved("maker", "GET", REQUESTS + "?staff=e1", null).body().path(0).path("status").asString(), "nothing is lost while the link is off");
        context.getBean(SettingOverrides.class).replace(Map.of());
        refused(422, "bnk.request_state", "maker", "POST", REQUESTS + "/" + disable.text("number") + "/retry", null);
        refused(422, "bnk.disable_stays", "checker", "POST", REQUESTS + "/" + disable.text("number") + "/reject", "{'reason':'No'}");
        assertEquals("1", saved("maker", "POST", "bnk/access/process", null).text("done"));
        assertEquals("Enable", saved("maker", "POST", SYNC, null).body().path("raised").path(0).path("kind").asString(), "still active in HR");

        var choices = saved("maker", "GET", "bnk/choices", null);
        assertEquals("001 true 3", choices.text("defaultCoreBranch") + " " + choices.text("linkOn") + " " + choices.body().path("staff").size());
    }

    /** The core's totals of a day land in the ledger through the account map. */
    private void gl() throws Exception {
        saved("maker", "PUT", "bnk/maps/gl", "{'coreAccount':'10001','accountCode':'1010'}");
        var day = TODAY.minusDays(8);
        refused(422, "bnk.unbalanced", "maker", "POST", "bnk/gl", gl(day, "5000", "4999"));
        created("bnk/gl", gl(day, "5000", "5000"));
        refused(409, "bnk.exists", "maker", "POST", "bnk/gl", gl(day, "1", "1"));
        refused(422, "bnk.unmapped", "checker", "POST", "bnk/gl/" + day + "/post", null);
        assertEquals("1", saved("maker", "GET", "bnk/gl?from=" + day + "&to=" + TODAY, null).body().path(0).path("unmapped").asString());
        saved("maker", "PUT", "bnk/maps/gl", "{'coreAccount':'40001','accountCode':'4000'}");
        refused(404, "bnk.not_found", "maker", "PUT", "bnk/maps/gl", "{'coreAccount':'40002','accountCode':'NONE'}");
        var extra = saved("maker", "PUT", "bnk/maps/gl", "{'coreAccount':'40002','accountCode':'4000'}");
        expect(204, "maker", "DELETE", "bnk/maps/gl/" + extra.text("id"), null);

        var wrong = "bnk/gl/" + TODAY.minusDays(7);
        created("bnk/gl", gl(TODAY.minusDays(7), "5", "5"));
        expect(204, "maker", "DELETE", wrong, null);
        refused(404, "bnk.not_found", "maker", "GET", wrong, null);

        var posted = saved("checker", "POST", "bnk/gl/" + day + "/post", null);
        assertEquals("Posted", posted.text("status"));
        assertNotNull(posted.text("journalId"));
        assertEquals("1010 5000.0000 0.0000,4000 0.0000 5000.0000", scalar("select string_agg(a.code || ' ' || l.debit || ' ' || l.credit, ',' order by a.code) from ledger.journal_lines l join ledger.accounts a on a.id = l.account_id "
            + "where l.journal_entry_id = '" + posted.text("journalId") + "'"));
        refused(422, "bnk.posted", "checker", "POST", "bnk/gl/" + day + "/post", null);
        refused(422, "bnk.posted", "maker", "DELETE", "bnk/gl/" + day, null);
        refused(409, "bnk.exists", "maker", "POST", "bnk/gl", gl(day, "1", "1"));
    }
}
