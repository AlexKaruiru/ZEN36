package com.zen36.infrastructure;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.ApiTest;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.stream.Collectors;
import java.util.stream.IntStream;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** Lists from an old system over HTTP: check only, all or nothing, rows that lean on rows above them, and a full-size file. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,inv,hr,edu", "zen36.education.currency-code=KES", "zen36.education.receivable-account-code=1100"})
class RowImportApiTests extends ApiTest {

    private Reply importRows(String list, boolean checkOnly, String... rows) throws Exception {
        return expect(200, "alice", "POST", list + "/import", "{'checkOnly':" + checkOnly + ",'rows':[" + String.join(",", rows) + "]}");
    }

    private int count(String list) throws Exception { return expect(200, "alice", "GET", list.equals("edu/students") ? list + "?year=" + LocalDate.now().getYear() : list, null).body().size(); }

    private static List<String> problems(Reply reply) {
        var found = new ArrayList<String>();
        reply.body().path("problems").forEach(p -> found.add(p.path("row").asInt() + " " + p.path("code").asString()));
        return found;
    }

    /** Check leaves nothing behind; then the same rows are saved; then every one of them is there already. */
    private void checkedThenSaved(String list, String takenCode, String... rows) throws Exception {
        var before = count(list);
        var check = importRows(list, true, rows);
        assertEquals(List.of(), problems(check));
        assertFalse(check.body().path("saved").asBoolean());
        assertEquals(before, count(list));
        assertTrue(importRows(list, false, rows).body().path("saved").asBoolean());
        assertEquals(before + rows.length, count(list));
        assertEquals(IntStream.rangeClosed(1, rows.length).mapToObj(i -> i + " " + takenCode).toList(), problems(importRows(list, false, rows)));
    }

    @Test
    void six_lists_come_in_checked_and_whole() throws Exception {
        checkedThenSaved("ledger/accounts", "ledger.account_code_taken", "{'code':'1100','name':'Trade receivables','type':'Asset'}", "{'code':'1200','name':'Stock','type':'Asset'}",
            "{'code':'2100','name':'Trade payables','type':'Liability'}", "{'code':'5100','name':'Stock differences','type':'Expense'}");
        // One good row among bad ones is not saved either, and the same code twice in a file is found.
        var before = count("ledger/accounts");
        assertEquals(List.of("2 request.invalid", "3 ledger.account_code_taken"), problems(importRows("ledger/accounts", false,
            "{'code':'1300','name':'Prepaid','type':'Asset'}", "{'code':'','name':'No code','type':'Asset'}", "{'code':'1300','name':'Prepaid again','type':'Asset'}")));
        assertEquals(before, count("ledger/accounts"));

        expect(201, "alice", "POST", "ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
        checkedThenSaved("ledger/ar/customers", "ledger.customer_code_taken",
            "{'code':'C001','name':'Baraka Stores','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':30,'creditLimit':50000}",
            "{'code':'C002','name':'Imani Traders','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':0}");
        assertEquals(List.of("1 ledger.account_not_found"), problems(importRows("ledger/ar/customers", true,
            "{'code':'C003','name':'Lost','currencyCode':'KES','receivableAccountCode':'9999','paymentTermsDays':0}")));
        checkedThenSaved("ledger/ap/suppliers", "ledger.supplier_code_taken",
            "{'code':'S001','name':'Rift Millers','currencyCode':'KES','payableAccountCode':'2100','paymentTermsDays':14}");
        checkedThenSaved("inv/items", "inv.item_exists",
            "{'code':'MAIZE-2KG','name':'Maize flour 2 kg','unit':'bag','inventoryAccountCode':'1200','adjustmentAccountCode':'5100','reorderLevel':20}");
        checkedThenSaved("hr/employees", "hr.employee_exists", "{'code':'E001','name':'Wanjiru Kamau','department':'Stores','hireDate':'2020-02-01','basicSalary':45000}");

        expect(201, "alice", "POST", "edu/grades", "{'code':'G7','name':'Grade 7','level':7}");
        expect(201, "alice", "POST", "edu/streams", "{'code':'7E','gradeCode':'G7','name':'7 East'}");
        var year = LocalDate.now().getYear();
        checkedThenSaved("edu/students", "edu.exists", "{'admissionNo':'A001','streamCode':'7E','year':" + year + ",'admittedOn':'" + year
            + "-01-10','firstName':'Amani','lastName':'Otieno','guardianPhone':'0700000001'}");
    }

    @Test
    void a_full_file_is_one_request_and_a_longer_one_is_refused() throws Exception {
        var start = System.nanoTime();
        assertTrue(expect(200, "alice", "POST", "hr/employees/import", employees(2000)).body().path("saved").asBoolean());
        var seconds = (System.nanoTime() - start) / 1e9;
        System.out.printf("2000 rows in %.1f s%n", seconds);
        assertTrue(seconds < 60);
        refused(400, "import.rows", "alice", "POST", "hr/employees/import", employees(2001));
        refused(400, "import.rows", "alice", "POST", "hr/employees/import", employees(0));
    }

    private static String employees(int count) {
        return IntStream.rangeClosed(1, count).mapToObj(i -> "{'code':'BIG%04d','name':'Employee %d','hireDate':'2021-01-01','basicSalary':30000}".formatted(i, i))
            .collect(Collectors.joining(",", "{'checkOnly':false,'rows':[", "]}"));
    }
}
