package com.zen36.education;

import com.zen36.ApiTest;
import java.util.List;
import java.util.stream.StreamSupport;
import tools.jackson.databind.JsonNode;

/** What the school tests share. */
abstract class SchoolTest extends ApiTest {

    Reply put(int status, String path, String json) throws Exception { return expect(status, "maker", "PUT", path, json); }

    Reply post(int status, String path, String json) throws Exception { return expect(status, "maker", "POST", path, json); }

    void removed(String path) throws Exception { expect(204, "maker", "DELETE", path, null); }

    void notRemoved(String path) throws Exception { refused(422, "edu.in_use", "maker", "DELETE", path, null); }

    void wrong(String method, String path, String json) throws Exception { refused(400, "edu.invalid", "maker", method, path, json); }

    static List<JsonNode> rows(JsonNode list) { return StreamSupport.stream(list.spliterator(), false).toList(); }

    /** One field of every row, amounts without zeros at the end. */
    static List<String> each(JsonNode list, String field) { return rows(list).stream().map(r -> plain(r.path(field))).toList(); }

    static String plain(JsonNode value) { return value.isNumber() ? value.decimalValue().stripTrailingZeros().toPlainString() : value.asString(); }

    static String fields(JsonNode row, String... names) { return String.join(" ", List.of(names).stream().map(n -> plain(row.path(n))).toList()); }

    static JsonNode of(JsonNode list, String field, String value) { return rows(list).stream().filter(r -> value.equals(plain(r.path(field)))).findFirst().orElseThrow(); }

    void money() throws Exception {
        accounts("1100 Asset", "4100 Income", "4110 Income", "4120 Income");
        created("ledger/currencies", "{'code':'KES','name':'Kenya shilling','decimalPlaces':2,'isBase':true}");
    }

    void admit(String no, String stream, int year, String on, String first, String last, String gender) throws Exception {
        created("edu/students", "{'admissionNo':'%s','streamCode':'%s','year':%d,'admittedOn':'%s','firstName':'%s','lastName':'%s','gender':'%s','guardianName':'Parent','guardianPhone':'0700000000'}"
            .formatted(no, stream, year, on, first, last, gender));
    }

    /** marks: "A1 90"; without a score the mark is removed. */
    static String marks(String subject, String stream, String... marks) {
        return "{'subjectCode':'" + subject + "','streamCode':'" + stream + "','marks':[" + String.join(",", List.of(marks).stream().map(m -> m.split(" "))
            .map(m -> "{'admissionNo':'" + m[0] + "','score':" + (m.length == 1 ? "null" : m[1]) + "}").toList()) + "]}";
    }

    void teacher(int year, String stream, String subject, String staffNo, String name, String user) throws Exception {
        post(200, "edu/teachers", "{'year':%d,'streamCode':'%s','subjectCode':%s,'staffNo':'%s','teacherName':'%s','userName':%s}"
            .formatted(year, stream, quoted(subject), staffNo, name, quoted(user)));
    }

    static String quoted(String value) { return value == null ? "null" : "'" + value + "'"; }

    /** parameters: 'grade':'G6' */
    List<List<String>> report(String code, String parameters) throws Exception {
        return rows(post(200, "rpt/reports/edu." + code + "/run", "{'parameters':{" + parameters + "}}").body().path("rows")).stream()
            .map(r -> rows(r).stream().map(v -> v.isNull() ? "-" : plain(v)).toList()).toList();
    }
}
