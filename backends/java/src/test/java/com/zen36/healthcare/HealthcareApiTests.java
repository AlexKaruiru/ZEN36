package com.zen36.healthcare;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import com.zen36.identity.application.DemoUserSeeder;
import com.zen36.sharedkernel.BusinessTime;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of an insured patient on the Java backend, from the appointment to the claim, and what else can go wrong on the way. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,hms,rpt", "zen36.healthcare.currency-code=KES", "zen36.healthcare.receivable-account-code=1100",
    "zen36.healthcare.pharmacy-warehouse-code=PHARM", "zen36.healthcare.drug-cost-account-code=5100"})
class HealthcareApiTests extends ApiTest {

    private static final String PATIENTS = "hms/patients";
    private static final String VISITS = "hms/visits";

    private static String day(int offset) { return BusinessTime.today().plusDays(offset).toString(); }

    private Reply change(int status, String path, String json) throws Exception { return expect(status, "maker", "PUT", path, json); }

    private Reply act(int status, String who, String path) throws Exception { return expect(status, who, "POST", path, "{}"); }

    private static String money(Reply bill) { return bill.number("total").toPlainString() + " " + bill.number("payerTotal").toPlainString() + " " + bill.number("patientTotal").toPlainString(); }

    @Test
    void insuredPatientFromTriageToClaim() throws Exception {
        stock();
        setup();
        register();
        appointments();
        var visit = clinicalWork();
        orders(visit);
        ward(visit);
        whoSeesWhat(visit);
        billing(visit);
        claimsAndReports(visit);
        kept(visit);
    }

    private void stock() throws Exception {
        accounts("1100 Asset", "1200 Asset", "3000 Equity", "4600 Income", "4610 Income", "4620 Income", "4630 Income", "5100 Expense", "5900 Expense");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        created("inv/warehouses", "{'code':'PHARM','name':'Pharmacy'}");
        created("inv/items", "{'code':'AMOX','name':'Amoxicillin 500mg','unit':'cap','inventoryAccountCode':'1200','adjustmentAccountCode':'5900'}");
        var receipt = created("inv/stock-documents", "{'kind':'Receipt','date':'" + day(-1) + "','warehouseCode':'PHARM','contraAccountCode':'3000','reference':'OPEN',"
            + "'lines':[{'itemCode':'AMOX','quantity':100,'unitCost':10}]}");
        approve("store.checker", "inv/stock-documents/" + receipt.text("id"));
    }

    private void setup() throws Exception {
        assertEquals("null", String.valueOf(created("hms/payers", "{'code':'cash','name':'Cash patients','kind':'Cash'}").text("customerCode")));
        assertEquals("PY-INS1", created("hms/payers", "{'code':'INS1','name':'Afya Insurance','kind':'Insurer','coPayPercent':10,'requiresPreAuth':true}").text("customerCode"));
        refused(409, "hms.exists", "maker", "POST", "hms/payers", "{'code':'INS1','name':'Again','kind':'Insurer'}");
        refused(400, "hms.invalid", "maker", "PUT", "hms/payers/CASH", "{'name':'Cash','coPayPercent':0,'requiresPreAuth':false,'isActive':false}");
        assertEquals("Afya", change(200, "hms/payers/INS1", "{'name':'Afya','coPayPercent':10,'requiresPreAuth':true,'isActive':true}").text("name"));

        var service = "{'code':'%s','name':'%s','department':'%s','incomeAccountCode':'%s','price':%s}";
        created("hms/services", service.formatted("CONS", "Consultation", "Consultation", "4600", "1000"));
        created("hms/services", service.formatted("FBC", "Full blood count", "Laboratory", "4610", "800"));
        created("hms/services", service.formatted("AMOX", "Amoxicillin", "Pharmacy", "4620", "50").replace("}", ",'itemCode':'amox'}"));
        created("hms/services", service.formatted("BED", "General ward bed", "Ward", "4630", "3000"));
        refused(400, "hms.invalid", "maker", "POST", "hms/services", service.formatted("PARA", "Paracetamol", "Pharmacy", "4620", "5"));
        assertEquals("4600", change(200, "hms/services/FBC", "{'name':'Full blood count','price':800,'isActive':true,'incomeAccountCode':'4600'}").text("incomeAccountCode"));
        change(200, "hms/services/FBC", "{'name':'Full blood count','price':800,'isActive':true,'incomeAccountCode':'4610'}");
        assertEquals("4610", change(200, "hms/services/FBC", "{'name':'Full blood count','price':800,'isActive':true}").text("incomeAccountCode"));

        var rate = "hms/services/CONS/payer-price";
        change(200, rate, "{'payerCode':'INS1','price':900}");
        assertEquals(1, change(200, rate, "{'payerCode':'INS1','price':1200}").body().path("payerPrices").size());
        refused(404, "hms.not_found", "maker", "PUT", rate, "{'payerCode':'CASH','price':1}");
        refused(400, "hms.invalid", "maker", "PUT", rate, "{'payerCode':'INS1','price':1,'excluded':true}");
        change(200, "hms/services/BED/payer-price", "{'payerCode':'INS1','excluded':true}");
        assertEquals(0, change(200, "hms/services/BED/payer-price", "{'payerCode':'INS1'}").body().path("payerPrices").size());

        created("hms/wards", "{'code':'W1','name':'General ward','bedCount':1,'bedServiceCode':'BED'}");
        created("hms/wards", "{'code':'M1','name':'Men','gender':'m','bedCount':2,'bedServiceCode':'BED'}");
        refused(404, "hms.not_found", "maker", "POST", "hms/wards", "{'code':'W2','name':'Two','bedCount':1,'bedServiceCode':'CONS'}");
        assertEquals(d("1"), change(200, "hms/wards/W1", "{'name':'Ward one','bedCount':1,'bedServiceCode':'BED'}").number("free"));

        var choices = get("hms/choices").body();
        assertEquals("true true KES 4 100", choices.path("billingReady").asBoolean() + " " + choices.path("pharmacyReady").asBoolean() + " " + choices.path("currencyCode").asString() + " "
            + choices.path("incomeAccounts").size() + " " + choices.path("items").path(0).path("quantity").decimalValue().stripTrailingZeros().toPlainString());
        assertEquals(1, get("hms/services?department=Pharmacy").body().size());
    }

    private void register() throws Exception {
        created(PATIENTS, "{'patientNo':'P001','firstName':'Grace','lastName':'Atieno','gender':'F','dateOfBirth':'1990-05-01','nationalId':'12345678','phone':'+254711000000'}");
        created(PATIENTS, "{'patientNo':'P002','firstName':'Peter','lastName':'Ouma','gender':'M'}");
        assertEquals("P0003 PP0003", number(created(PATIENTS, "{'firstName':'Ruth','lastName':'Naliaka','gender':'f'}")));
        refused(409, "hms.exists", "maker", "POST", PATIENTS, "{'firstName':'Grace','lastName':'Atieno','gender':'F','nationalId':'12345678'}");
        refused(400, "hms.invalid", "maker", "POST", PATIENTS, "{'firstName':'Grace','lastName':'Atieno','gender':'X'}");
        refused(400, "hms.invalid", "maker", "POST", PATIENTS, "{'firstName':'Grace','lastName':'Atieno','gender':'F','dateOfBirth':'" + day(1) + "'}");
        change(200, PATIENTS + "/P0003", "{'firstName':'Ruth','lastName':'Naliaka','gender':'F','phone':'+254733000000'}");
        assertEquals("P0003 1 1 0", get(PATIENTS).body().path(0).path("patientNo").asString() + " " + get(PATIENTS + "?q=ruth nal").body().size() + " " + get(PATIENTS + "?q=12345678").body().size()
            + " " + get(PATIENTS + "?q=%").body().size());
        refused(404, "hms.not_found", "maker", "PUT", PATIENTS + "/P001/cover", "{'payerCode':'CASH','memberNo':'1'}");
        change(200, PATIENTS + "/P001/cover", "{'payerCode':'INS1','memberNo':'OLD','validTo':'" + day(-1) + "'}");
        refused(422, "hms.no_cover", "maker", "POST", VISITS, "{'patientNo':'P001','payerCode':'INS1'}");
        assertEquals(1, change(200, PATIENTS + "/P001/cover", "{'payerCode':'INS1','memberNo':'AFYA-7788','validTo':'" + day(400) + "'}").body().path("covers").size());
    }

    private static String number(Reply patient) { return patient.text("patientNo") + " " + patient.text("customerCode"); }

    private void appointments() throws Exception {
        var at = OffsetDateTime.now(ZoneOffset.UTC).plusDays(1).withHour(9).withMinute(0).withSecond(0).withNano(0);
        var json = "{'patientNo':'%s','clinician':'dr.mwangi','startsAt':'%s','minutes':20,'reason':'Fever'}";
        var first = created("hms/appointments", json.formatted("P001", at));
        refused(422, "hms.slot_taken", "maker", "POST", "hms/appointments", json.formatted("P002", at.plusMinutes(10)));
        refused(400, "hms.invalid", "maker", "POST", "hms/appointments", json.formatted("P002", at.minusDays(3)));
        var second = created("hms/appointments", json.formatted("P002", at.plusMinutes(20)));
        assertEquals("2 0", get("hms/appointments?date=" + at.toLocalDate()).body().size() + " " + get("hms/appointments?clinician=nobody&date=" + at.toLocalDate()).body().size());
        assertEquals(2, get("hms/appointments?date=" + at.toLocalDate().minusDays(20) + "&to=" + at.toLocalDate()).body().size());
        refused(400, "hms.invalid", "maker", "GET", "hms/appointments?date=2027-03-01&to=2027-05-02", null);
        assertEquals("Cancelled", act(200, "maker", "hms/appointments/" + first.text("id") + "/cancel").text("status"));
        refused(404, "hms.not_found", "maker", "POST", "hms/appointments/" + first.text("id") + "/arrive", "{}");
        var arrived = act(200, "maker", "hms/appointments/" + second.text("id") + "/arrive");
        assertEquals("Arrived V" + day(0).substring(2).replace("-", "") + "-0001", arrived.text("status") + " " + arrived.text("visitNo")); // paid in cash
    }

    private String clinicalWork() throws Exception {
        var visit = created(VISITS, "{'patientNo':'P001','payerCode':'INS1'}");
        refused(422, "hms.visit_open", "maker", "POST", VISITS, "{'patientNo':'P001'}");
        assertEquals("Triage AFYA-7788", visit.text("stage") + " " + visit.text("memberNo"));
        var url = VISITS + "/" + visit.text("visitNo");
        refused(400, "hms.invalid", "maker", "POST", url + "/vitals", "{'systolic':118}");
        refused(400, "hms.invalid", "maker", "POST", url + "/vitals", "{'temperatureC':384}");
        var measured = expect(200, "maker", "POST", url + "/vitals", "{'temperatureC':38.4,'pulse':96,'systolic':118,'diastolic':76,'weightKg':64,'heightCm':160}");
        assertEquals("Consultation 25", measured.text("stage") + " " + measured.body().path("vitals").path(0).path("bmi").decimalValue().stripTrailingZeros().toPlainString());
        expect(200, "maker", "POST", url + "/notes", "{'kind':'Complaint','text':'Fever for three days'}");
        refused(400, "hms.invalid", "maker", "POST", url + "/diagnoses", "{'icd10Code':'2J','description':'Wrong'}");
        expect(200, "maker", "POST", url + "/diagnoses", "{'icd10Code':'R50','description':'Fever'}");
        refused(409, "hms.exists", "maker", "POST", url + "/diagnoses", "{'icd10Code':'r50','description':'Fever'}");
        var diagnoses = expect(200, "maker", "POST", url + "/diagnoses", "{'icd10Code':'J02.9','description':'Acute pharyngitis','primary':true}").body().path("diagnoses");
        assertEquals("J02.9 true false", diagnoses.path(0).path("icd10Code").asString() + " " + diagnoses.path(0).path("primary").asBoolean() + " " + diagnoses.path(1).path("primary").asBoolean());
        refused(400, "hms.invalid", "maker", "POST", url + "/stage?stage=Ward", "{}");
        return url;
    }

    private String order(String visit, String service, String quantity) throws Exception {
        return "hms/orders/" + created(visit + "/orders", "{'serviceCode':'" + service + "'" + (quantity == null ? "" : ",'quantity':" + quantity) + "}").text("id");
    }

    private void orders(String visit) throws Exception {
        var consultation = order(visit, "CONS", null);
        var lab = order(visit, "FBC", "1");
        var mistake = order(visit, "FBC", "2");
        var drugs = order(visit, "AMOX", "10");
        var tooMany = order(visit, "AMOX", "500");
        refused(400, "hms.invalid", "maker", "POST", visit + "/orders", "{'serviceCode':'BED'}");
        refused(400, "hms.invalid", "maker", "POST", visit + "/orders", "{'serviceCode':'CONS','quantity':0}");
        var now = get(visit);
        assertEquals("Pharmacy 5 3600 3240 360", now.text("stage") + " " + now.text("pendingOrders") + " " + money(now)); // the insurer's own rate, less 10%

        assertEquals("Cancelled", act(200, "maker", mistake + "/cancel").text("status"));
        assertEquals("2000 1800 200", money(get(visit)));
        assertEquals(1, get("hms/orders/worklist?department=Laboratory").body().size());
        refused(422, "hms.order_state", "maker", "POST", lab + "/done", "{}");
        assertEquals("true", expect(200, "lab.tech", "POST", lab + "/result", "{'result':'WBC 13.2 (high)','abnormal':true}").text("abnormal"));
        refused(403, "hms.same_person", "lab.tech", "POST", lab + "/verify", "{}");
        var verified = act(200, "lab.lead", lab + "/verify");
        assertEquals("Verified lab.lead", verified.text("status") + " " + verified.text("verifiedBy"));
        refused(422, "hms.order_state", "lab.tech", "POST", lab + "/result", "{'result':'Changed'}");

        assertEquals("Dispensed", act(200, "pharmacist", drugs + "/dispense").text("status"));
        refused(422, "hms.order_state", "pharmacist", "POST", drugs + "/dispense", "{}");
        assertEquals(422, send("pharmacist", "POST", tooMany + "/dispense", "{}").status()); // not enough in the store
        act(200, "maker", tooMany + "/cancel");
        act(200, "maker", consultation + "/done");
        assertEquals(d("90"), new Reply(200, get("inv/balances?itemCode=AMOX&warehouseCode=PHARM").body().path(0)).number("quantity"));
        balances("1200 900", "5100 100");
    }

    private void ward(String visit) throws Exception {
        refused(400, "hms.invalid", "maker", "POST", visit + "/admit", "{'wardCode':'M1'}"); // men only
        refused(400, "hms.invalid", "maker", "POST", visit + "/admit", "{'wardCode':'W1','bedNo':'2'}");
        assertEquals("Ward 1", inBed(expect(200, "maker", "POST", visit + "/admit", "{'wardCode':'W1','bedNo':'1'}")));
        assertEquals("1 1", get("hms/wards/patients").body().path(0).path("bedNo").asString() + " " + get("hms/wards/patients").body().path(0).path("nights").asInt());
        var other = VISITS + "/" + get(PATIENTS + "/P002").text("openVisitNo");
        refused(422, "hms.ward_full", "maker", "POST", other + "/admit", "{'wardCode':'W1'}");
        expect(200, "maker", "POST", other + "/admit", "{'wardCode':'M1'}");
        assertEquals("Ward 2", inBed(expect(200, "maker", "POST", other + "/admit", "{'wardCode':'M1','bedNo':'2'}"))); // another bed
        refused(422, "hms.bed_in_use", "maker", "PUT", "hms/wards/M1", "{'name':'Men','bedCount':1,'bedServiceCode':'BED'}");
        refused(422, "hms.in_bed", "maker", "POST", visit + "/bill", "{}");
        assertEquals("Billing 5500 4950 550", act(200, "maker", visit + "/discharge").text("stage") + " " + money(get(visit)));
        refused(404, "hms.not_found", "maker", "POST", visit + "/discharge", "{}");
    }

    private static String inBed(Reply visit) { return visit.text("stage") + " " + visit.text("bedNo"); }

    /** The clinical record is for clinicians. */
    private void whoSeesWhat(String visit) throws Exception {
        context.getBean(DemoUserSeeder.class).seed("123456");
        for (var expected : List.of("reception 0 0 0", "nurse 1 0 0", "doctor 1 1 2")) {
            var user = expected.split(" ")[0];
            var seen = expect(200, "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'" + user + "','password':'123456'}").text("accessToken"), "GET", visit, null).body();
            assertEquals(expected, user + " " + seen.path("vitals").size() + " " + seen.path("notes").size() + " " + seen.path("diagnoses").size());
        }
    }

    private void billing(String visit) throws Exception {
        refused(422, "hms.pre_auth_required", "maker", "POST", visit + "/bill", "{}");
        assertEquals("PA-5521", change(200, visit + "/pre-auth?number=PA-5521", null).text("preAuthNo"));
        var bill = act(200, "maker", visit + "/bill");
        assertEquals("5500 4950 550 2", money(bill) + " " + bill.body().path("invoices").size());
        refused(422, "hms.visit_closed", "maker", "POST", visit + "/bill", "{}");
        refused(422, "hms.visit_closed", "maker", "POST", visit + "/notes", "{'kind':'Progress','text':'After billing'}");
        rebilling(visit);
        assertEquals("PP001 550,PY-INS1 4950,PY-INS1 4950", scalar("SELECT string_agg(c.code || ' ' || trim_scale(i.gross_total), ',' ORDER BY c.code) FROM ledger.ar_invoices i JOIN ledger.customers c ON c.id = i.customer_id"));
        assertEquals(d("5500"), new Reply(200, get(VISITS + "/billed?from=" + day(-1) + "&to=" + day(0)).body().path(0)).number("total"));
        assertEquals("J02.9 Acute pharyngitis", get(PATIENTS + "/P001/visits").body().path(0).path("diagnosis").asString());
        assertEquals(1, get(VISITS + "/queue").body().size());
        assertEquals(0, get(VISITS + "/queue?stage=Billing").body().size());
    }

    /** Finance rejects the claim: the visit opens again, gets one more charge for the insurer only, and only the claim is billed anew. */
    private void rebilling(String visit) throws Exception {
        refused(422, "hms.nothing_rejected", "maker", "POST", visit + "/reopen", "{}");
        assertTrue(sqlRefused("UPDATE hms.visits SET closed_at = NULL WHERE closed_at IS NOT NULL"));
        var claim = scalar("SELECT i.id::text FROM ledger.ar_invoices i JOIN ledger.customers c ON c.id = i.customer_id WHERE c.code = 'PY-INS1'");
        expect(200, "checker", "POST", "ledger/ar/invoices/" + claim + "/reject", "{'remarks':'Wrong member'}");
        assertEquals("Waiting Rejected", states(get(visit + "/bill")));
        assertNull(act(200, "maker", visit + "/reopen").body().path("closedAt").stringValue(null));
        assertEquals("Billing", get(visit).text("stage"));
        refused(422, "hms.nothing_rejected", "maker", "POST", visit + "/reopen", "{}");
        assertEquals("Waiting Rejected Waiting", states(act(200, "maker", visit + "/bill")));
        assertEquals("PP001 HMS-1 1,PY-INS1 HMS-1-C 1,PY-INS1 HMS-1-C-2 1", scalar("SELECT string_agg(c.code || ' ' || regexp_replace(i.reference, 'HMS-[^-]*-?[0-9]+', 'HMS-1') || ' 1', ',' ORDER BY i.number)"
            + " FROM ledger.ar_invoices i JOIN ledger.customers c ON c.id = i.customer_id"));
        assertTrue(sqlRefused("UPDATE hms.visit_invoices SET claim_batch = 'X' WHERE rejected_on IS NOT NULL"));
        assertEquals(1, get("hms/claims?from=" + day(-1) + "&to=" + day(0)).body().size());
    }

    private static String states(Reply bill) { return String.join(" ", bill.body().path("invoices").valueStream().map(i -> i.path("state").asString()).toList()); }

    private String report(String code) throws Exception {
        return expect(200, "maker", "POST", "rpt/reports/hms." + code + "/run", "{'parameters':{" + ("census".equals(code) ? "" : "'from':'" + day(-1) + "','to':'" + day(0) + "'") + "}}").body().path("rows")
            .toString();
    }

    private void claimsAndReports(String visit) throws Exception {
        var claim = get("hms/claims?payer=ins1&from=" + day(-1) + "&to=" + day(0)).body().path(0);
        assertEquals("Pending PA-5521 AFYA-7788", claim.path("status").asString() + " " + claim.path("preAuthNo").asString() + " " + claim.path("memberNo").asString());
        var submit = "{'payerCode':'INS1','year':" + day(0).substring(0, 4) + ",'month':" + Integer.parseInt(day(0).substring(5, 7)) + ",'batch':'AFYA-1'}";
        assertEquals(d("4950"), expect(200, "maker", "POST", "hms/claims/submit", submit).number("amount"));
        refused(404, "hms.not_found", "maker", "POST", "hms/claims/submit", submit);
        assertEquals("0 1", get("hms/claims?status=Pending&from=" + day(-1) + "&to=" + day(0)).body().size() + " " + get("hms/claims?status=Submitted&from=" + day(-1) + "&to=" + day(0)).body().size());

        assertTrue(report("census").contains("\"M1\",\"Men\",2,1,1,50"), report("census"));
        assertTrue(report("revenue").startsWith("[[\"Consultation\",1,1080"), report("revenue"));
        assertTrue(report("top_diagnoses").startsWith("[[1,\"J02.9\",\"Acute pharyngitis\",1]"), report("top_diagnoses"));
        assertTrue(report("claims").contains("AFYA-1"), report("claims"));
        assertTrue(report("drug_usage").startsWith("[[\"AMOX\",\"AMOX\",\"Amoxicillin\",1,10"), report("drug_usage"));
    }

    private void kept(String visit) throws Exception {
        assertEquals("Deceased", expect(200, "maker", "POST", PATIENTS + "/P0003/death?on=" + day(0), "{}").text("status"));
        refused(422, "hms.patient_deceased", "maker", "POST", VISITS, "{'patientNo':'P0003'}");
        var number = visit.substring(visit.lastIndexOf('/') + 1);
        for (var sql : List.of("UPDATE hms.patients SET patient_no = 'P999' WHERE patient_no = 'P001'", "DELETE FROM hms.patients WHERE patient_no = 'P002'",
            "UPDATE hms.visits SET payer_code = 'CASH' WHERE visit_no = '" + number + "'", "UPDATE hms.clinical_notes SET text = 'changed'", "UPDATE hms.charges SET quantity = 1",
            "DELETE FROM hms.visit_invoices")) {
            assertTrue(sqlRefused(sql), sql);
        }
        assertFalse(sqlRefused("SELECT 1"));
    }
}
