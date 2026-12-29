package com.zen36.education;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.identity.application.DemoUserSeeder;
import java.util.HashSet;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;
import tools.jackson.databind.JsonNode;

/** The rules of the .NET unit tests of the school pack, through the API: Grade 6 East and West with a CAT (out of 50) and an end of term exam. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,edu,rpt", "zen36.education.currency-code=KES", "zen36.education.receivable-account-code=1100"})
class SchoolRulesApiTests extends SchoolTest {

    private static final String LESSONS = "[{'streamCode':'G6E','subjectCode':'MATH','lessonsPerWeek':6},{'streamCode':'G6E','subjectCode':'ENG','lessonsPerWeek':5},"
        + "{'streamCode':'G6E','subjectCode':'SCI','lessonsPerWeek':4},{'streamCode':'G6W','subjectCode':'MATH','lessonsPerWeek':6},{'streamCode':'G6W','subjectCode':'ENG','lessonsPerWeek':5},"
        + "{'streamCode':'G6W','subjectCode':'SCI','lessonsPerWeek':4}]";

    private String teacher;

    @Test
    void schoolRules() throws Exception {
        money();
        setup();
        positions();
        combinationAndReports();
        fees();
        rosters();
        timetable();
        byHand();
        cover();
        setupCorrected();
        promotion();
    }

    private void setup() throws Exception {
        context.getBean(DemoUserSeeder.class).seed("123456");
        teacher = "Bearer " + expect(200, null, "POST", "iam/auth/login", "{'userName':'teacher','password':'123456'}").text("accessToken");
        created("edu/terms", "{'code':'T1','year':2027,'number':1,'name':'Term 1','startDate':'2027-01-06','endDate':'2027-04-04'}");
        created("edu/terms", "{'code':'T2','year':2027,'number':2,'name':'Term 2','startDate':'2027-05-03','endDate':'2027-08-06'}");
        created("edu/grades", "{'code':'G6','name':'Grade 6','level':6}");
        created("edu/grades", "{'code':'G7','name':'Grade 7','level':7}");
        for (var stream : List.of("G6E G6 East", "G6W G6 West", "G7E G7 East")) {
            var s = stream.split(" ");
            created("edu/streams", "{'code':'%s','gradeCode':'%s','name':'%s'}".formatted((Object[]) s));
        }
        refused(409, "edu.exists", "maker", "POST", "edu/streams", "{'code':'G6X','gradeCode':'G6','name':'East'}");
        for (var subject : List.of("MATH Mathematics Sciences", "ENG English Languages", "SCI Science Sciences")) {
            created("edu/subjects", "{'code':'%s','name':'%s','department':'%s'}".formatted((Object[]) subject.split(" ")));
        }
        created("edu/grading-scales", "{'code':'STD','name':'Standard','bands':[{'min':80,'grade':'A','points':12},{'min':70,'grade':'B','points':9},{'min':60,'grade':'C','points':6},"
            + "{'min':50,'grade':'D','points':3},{'min':0,'grade':'E','points':1}]}");
        admit("A1", "G6E", 2027, "2027-01-06", "Amina", "Otieno", "F");
        admit("A2", "G6E", 2027, "2027-01-06", "Brian", "Otieno", "F");
        admit("B1", "G6W", 2027, "2027-01-06", "Chao", "Otieno", "F");
        admit("B2", "G6W", 2027, "2027-01-06", "Dida", "Otieno", "F");
        teacher(2027, "G6E", "MATH", "T01", "Mary W", "mary");
        teacher(2027, "G6W", "MATH", "T01", "Mary W", "mary");
        teacher(2027, "G6E", "ENG", "T02", "John K", "Teacher"); // signs in as teacher
        teacher(2027, "G6W", "ENG", "T04", "Ruth N", null);
        teacher(2027, "G6E", "SCI", "T03", "Peter O", "peter");
        teacher(2027, "G6W", "SCI", "T03", "Peter O", "peter");
        teacher(2027, "G6E", null, "T03", "Peter O", null);
        teacher(2027, "G6W", null, "T09", "Wrong", null);
        teacher(2027, "G6W", null, "T04", "Ruth N", null); // replaces
        assertEquals(8, get("edu/teachers?year=2027").body().size());
        created("edu/exams", "{'code':'CAT1','name':'CAT 1','termCode':'T1','satOn':'2027-02-10','outOf':50,'scaleCode':'STD'}");
        created("edu/exams", "{'code':'END1','name':'End of term 1','termCode':'T1','satOn':'2027-03-30','outOf':100,'scaleCode':'std'}");
        enter("CAT1", marks("MATH", "G6E", "A1 40", "A2 30"), marks("MATH", "G6W", "B1 45", "B2 30"), marks("ENG", "G6E", "A1 35", "A2 25"), marks("ENG", "G6W", "B1 40"));
        enter("END1", marks("MATH", "G6E", "A1 70", "A2 70"), marks("MATH", "G6W", "B1 70", "B2 70"), marks("ENG", "G6E", "A1 70", "A2 50"), marks("ENG", "G6W", "B1 70", "B2 70"));
        created("edu/combinations", "{'code':'TERM1','name':'Term 1 2027','year':2027,'termCode':'T1','scaleCode':'STD','parts':[{'examCode':'CAT1','weight':30},{'examCode':'END1','weight':70}]}");
    }

    private void enter(String exam, String... marks) throws Exception {
        for (var m : marks) {
            post(200, "edu/exams/" + exam + "/marks", m);
        }
    }

    private void positions() throws Exception {
        var cat = get("edu/results?source=cat1&grade=G6").body();
        assertEquals(List.of("B1", "A1", "B2", "A2"), each(cat, "admissionNo"));
        assertEquals("75 B 2 1", fields(cat.get(1), "mean", "meanGrade", "gradePosition", "streamPosition"));
        assertEquals("60 1", fields(cat.get(2), "mean", "subjects")); // B2 missed English
        assertEquals(List.of("1", "1", "1", "4"), each(get("edu/results?source=END1&grade=G6").body(), "gradePosition"));
        assertEquals(List.of("B1", "B2"), each(get("edu/results?source=END1&grade=G6&stream=g6w").body(), "admissionNo"));

        // A teacher enters the marks of their own subject and stream, and sees no results before they are published.
        var marks = "edu/exams/END1/marks";
        refused(422, "edu.not_published", teacher, "GET", "edu/results?source=CAT1&grade=G6", null);
        refused(403, "edu.not_your_class", teacher, "POST", marks, marks("MATH", "G6E", "A1 71"));
        refused(403, "edu.not_your_class", teacher, "GET", marks + "?stream=G6E&subject=MATH", null);
        refused(400, "edu.invalid", teacher, "POST", marks, marks("ENG", "G6E", "B1 50")); // not in East
        assertEquals("1 0", fields(expect(200, teacher, "POST", marks, marks("ENG", "G6E", "A1 72")).body(), "saved", "removed"));
        assertEquals("0 1", fields(expect(200, teacher, "POST", marks, marks("ENG", "G6E", "A1")).body(), "saved", "removed"));
        expect(200, teacher, "POST", marks, marks("ENG", "G6E", "A1 70"));
        expect(200, teacher, "POST", marks, marks("ENG", "G6W", "B1 70")); // Ruth has no sign-in
        var sheets = expect(200, teacher, "GET", "edu/exams/end1", null).body().path("sheets");
        assertEquals(List.of("true", "false", "false", "true", "false", "false"), each(sheets, "canEnter")); // by stream: ENG, MATH, SCI
        assertEquals(List.of("2", "2", "0", "2", "2", "0"), each(sheets, "entered"));

        post(200, "edu/exams/CAT1/publish", null);
        assertEquals(4, expect(200, teacher, "GET", "edu/results?source=CAT1&grade=G6", null).body().size());
        refused(422, "edu.not_published", teacher, "GET", "edu/results?source=TERM1&grade=G6", null);
        post(200, "edu/exams/CAT1/reopen", null);
        refused(422, "edu.not_published", teacher, "GET", "edu/results?source=CAT1&grade=G6", null);
        post(200, "edu/exams/CAT1/publish", null);
        post(200, "edu/exams/END1/publish", null);
        refused(422, "edu.exam_not_open", "maker", "PUT", "edu/exams/CAT1", "{'name':'Late','satOn':'2027-01-20','scaleCode':'STD'}");
    }

    private void combinationAndReports() throws Exception {
        var combined = get("edu/results?source=TERM1&grade=G6").body();
        assertEquals(List.of("B1", "A1", "B2", "A2"), each(combined, "admissionNo"));
        assertEquals(List.of("74.5", "71.5", "68.5", "58.5"), each(combined, "mean"));
        var slip = get("edu/results/slip?source=TERM1&admissionNo=a1").body();
        assertEquals("East Peter O 1 2 2 4", fields(slip, "streamName", "classTeacher", "streamPosition", "streamCount", "gradePosition", "gradeCount"));
        assertEquals("73 B Mary W 2", fields(of(slip.path("subjects"), "subjectCode", "MATH"), "score", "grade", "teacher", "gradePosition"));

        var term = "'source':'TERM1','grade':'G6'";
        assertEquals(List.of(List.of("1", "West", "Ruth N", "2", "71.5", "B", "3.25"), List.of("2", "East", "Peter O", "2", "65", "C", "-3.25")), report("stream_ranking", term));
        var teachers = report("teacher_performance", "'source':'TERM1'");
        assertTrue(teachers.contains(List.of("G6", "Mathematics", "Mary W", "T01", "East, West", "4", "70.75", "B", "0", "1")), teachers.toString());
        assertEquals(List.of("Ruth N", "John K"), teachers.stream().filter(r -> r.get(1).equals("English")).map(r -> r.get(2)).toList());
        assertEquals("Ruth N", report("class_teacher_performance", term).getFirst().get(3));
        assertEquals(4, report("subject_analysis", term).size());
        assertEquals(List.of("B1", "B2"), report("merit_list", term + ",'stream':'G6W'").stream().map(r -> r.get(2)).toList());
        var trend = report("student_trend", "'admissionNo':'A1','year':'2027'");
        assertEquals(List.of("CAT 1", "End of term 1", "Term 1 2027"), trend.stream().map(List::getFirst).toList());
        assertEquals(List.of("75 -", "70 -5", "71.5 1.5"), trend.stream().map(r -> r.get(2) + " " + r.get(8)).toList());
        assertEquals("West", report("grade_trend", "'grade':'G6','year':'2027'").getFirst().get(5));
    }

    private void bed(String student, String dormitory, String bed) throws Exception {
        post(200, "edu/boarding/allocations", "{'admissionNo':'%s','termCode':'T1','dormitoryCode':'%s','bedNo':%s}".formatted(student, dormitory, quoted(bed)));
    }

    private void fees() throws Exception {
        refused(404, "edu.not_found", "maker", "POST", "edu/fees/bill", "{'termCode':'T1'}"); // no fees yet
        var lines = "'lines':[{'description':'Tuition','incomeAccountCode':'4100','amount':25000},{'description':'Bus - Route A','incomeAccountCode':'4120','amount':8000,'optional':true},"
            + "{'description':'Bus - Route B','incomeAccountCode':'4120','amount':10000,'optional':true},{'description':'Boarding','incomeAccountCode':'4110','amount':20000,'boardersOnly':true}]";
        assertEquals(List.of("G6", "G7"), each(put(200, "edu/fees/structures/slab", "{'termCode':'T1','fromGradeCode':'G7','toGradeCode':'G6'," + lines + "}").body(), "gradeCode"));
        wrong("PUT", "edu/fees/options", "{'termCode':'T1','admissionNo':'A1','items':['Swimming']}");
        put(200, "edu/fees/options", "{'termCode':'T1','admissionNo':'A1','items':['bus - route a']}");
        wrong("POST", "edu/fees/bursaries", "{'termCode':'T1','admissionNo':'A2','name':'Both','percent':10,'amount':100}");
        created("edu/fees/bursaries", "{'termCode':'T1','admissionNo':'A2','name':'County bursary','percent':50}");
        created("edu/fees/bursaries", "{'termCode':'T1','admissionNo':'B1','name':'Full scholarship','amount':30000}");
        created("edu/fees/bursaries", "{'termCode':'T1','admissionNo':'B2','name':'Sibling','percent':10}");
        created("edu/fees/bursaries", "{'termCode':'T1','admissionNo':'B2','name':'Mistake','percent':90}");
        removed("edu/fees/bursaries/T1/B2/mistake");

        // A1 tuition and bus; A2 half; B1 all covered: no invoice, and 5,000 of the scholarship left; B2 a tenth off.
        assertEquals("4 0 68000 40000", fields(post(200, "edu/fees/bill", "{'termCode':'T1','gradeCode':'G6'}").body(), "billed", "alreadyBilled", "amount", "discount"));
        assertEquals("3", scalar("SELECT COUNT(*) FROM ledger.ar_invoices"));

        // Afterwards B1 becomes a boarder and A2 takes the bus: only that is billed.
        created("edu/boarding/dormitories", "{'code':'KIL','name':'Kilimanjaro','gender':'F','capacity':2}");
        created("edu/boarding/dormitories", "{'code':'SIM','name':'Simba','gender':'M','capacity':40}");
        bed("B1", "KIL", "1");
        wrong("POST", "edu/boarding/allocations", "{'admissionNo':'A1','termCode':'T1','dormitoryCode':'KIL','bedNo':'1'}"); // taken
        wrong("POST", "edu/boarding/allocations", "{'admissionNo':'A1','termCode':'T1','dormitoryCode':'SIM'}"); // boys only
        put(200, "edu/fees/options", "{'termCode':'T1','admissionNo':'A2','items':['Bus - Route B']}");
        assertEquals("2 2 20000", fields(post(200, "edu/fees/bill", "{'termCode':'T1'}").body(), "billed", "alreadyBilled", "amount"));
        assertEquals("15000", scalar("SELECT TRUNC(gross_total) FROM ledger.ar_invoices WHERE reference = 'FEES-T1-B1-2'"));
        assertEquals("0", fields(post(200, "edu/fees/bill", "{'termCode':'T1'}").body(), "billed"));
        refused(422, "edu.item_billed", "maker", "PUT", "edu/fees/options", "{'termCode':'T1','admissionNo':'A2','items':[]}");
        var statement = get("edu/fees/statement/B1").body();
        assertEquals("15000 30000", fields(statement, "billed", "discount"));
        assertTrue(statement.path("invoices").get(0).path("invoiceNumber").isNull());
        assertEquals(List.of("Tuition"), each(statement.path("invoices").get(0).path("items"), "description"));

        // An invoice the ledger has already is recorded, not raised again.
        admit("A3", "G6E", 2027, "2027-01-20", "Esi", "Mwangi", "F");
        created("ledger/ar/customers", "{'code':'SA3','name':'Esi Mwangi','currencyCode':'KES','receivableAccountCode':'1100','paymentTermsDays':0}");
        created("ledger/ar/invoices", "{'customerCode':'SA3','invoiceDate':'2027-01-20','reference':'FEES-T1-A3','description':'earlier','lines':[{'description':'Tuition','incomeAccountCode':'4100',"
            + "'quantity':1,'unitPrice':25000}]}");
        assertEquals("1 25000", fields(post(200, "edu/fees/bill", "{'termCode':'T1'}").body(), "billed", "amount"));
        assertEquals("1", scalar("SELECT COUNT(*) FROM ledger.ar_invoices WHERE customer_code = 'SA3'"));

        refused(422, "edu.structure_billed", "maker", "PUT", "edu/fees/structures/slab", "{'termCode':'T1','fromGradeCode':'G6','toGradeCode':'G7'," + lines + "}");
        var copied = post(200, "edu/fees/structures/copy", "{'fromTermCode':'T1','toTermCode':'T2','increasePercent':10}").body();
        assertEquals(List.of("27500", "22000", "11000", "8800"), each(copied.get(0).path("lines"), "amount"));
        assertTrue(post(200, "edu/fees/structures/copy", "{'fromTermCode':'T1','toTermCode':'T2'}").body().isEmpty());

        // The beds of next term.
        bed("A1", "KIL", "2");
        wrong("POST", "edu/boarding/allocations", "{'admissionNo':'A2','termCode':'T1','dormitoryCode':'KIL'}"); // full
        bed("A1", "KIL", "3"); // another bed in a full dormitory
        assertEquals("2 0", fields(of(get("edu/boarding/occupancy?term=T1").body(), "dormitoryCode", "KIL"), "occupied", "free"));
        post(200, "edu/students/A3/leave", "{'status':'Left','on':'2027-04-01'}");
        refused(422, "edu.student_inactive", "maker", "POST", "edu/boarding/allocations", "{'admissionNo':'A3','termCode':'T1','dormitoryCode':'KIL'}");
        var next = "{'fromTermCode':'T1','toTermCode':'T2'}";
        assertEquals("2 0", fields(post(200, "edu/boarding/roll-over", next).body(), "copied", "alreadyAllocated"));
        assertEquals("0 2", fields(post(200, "edu/boarding/roll-over", next).body(), "copied", "alreadyAllocated"));
        assertEquals(List.of("1", "3"), each(get("edu/boarding/boarders?term=T2").body(), "bedNo"));
        expect(200, "maker", "DELETE", "edu/boarding/allocations/T2/A1", null);
        refused(404, "edu.not_found", "maker", "DELETE", "edu/boarding/allocations/T2/A1", null);
        assertEquals(List.of("Kilimanjaro 1 B1 Chao Otieno F"), report("boarding_list", "'term':'T2'").stream().map(r -> String.join(" ", r)).toList());
    }

    private static List<String> staff(JsonNode slots, int from, int to) { return rows(slots).subList(from, to).stream().flatMap(s -> each(s.path("teachers"), "staffNo").stream()).toList(); }

    private void rosters() throws Exception {
        var roster = created("edu/duty-rosters", "{'code':'TOD','name':'Teacher on duty','termCode':'T1','startDate':'2027-01-11','endDate':'2027-01-22','teachersPerSlot':2,'slotLength':'Day',"
            + "'away':[{'staffNo':'t02','from':'2027-01-11','to':'2027-01-15'}]}").body(); // the four who teach
        assertEquals(10, roster.path("slots").size());
        assertTrue(roster.path("shortSlots").isEmpty());
        assertFalse(staff(roster.path("slots"), 0, 5).contains("T02"));
        for (var staffNo : List.of("T01", "T02", "T03", "T04")) {
            assertEquals(5, staff(roster.path("slots"), 0, 10).stream().filter(staffNo::equals).count(), staffNo); // T02 catches up
        }
        var again = post(200, "edu/duty-rosters/TOD/regenerate", "{'fromDate':'2027-01-18','away':[{'staffNo':'T01','from':'2027-01-18','to':'2027-01-22'}]}").body().path("slots");
        assertEquals(10, again.size());
        assertFalse(staff(again, 5, 10).contains("T01"));
        var tuesday = staff(again, 6, 7);
        var swap = "{'date':'2027-01-19','fromStaffNo':'%s','toStaffNo':'%s','toName':'Guest Teacher'}";
        post(200, "edu/duty-rosters/TOD/swap", swap.formatted(tuesday.getFirst(), "T09"));
        assertTrue(each(get("edu/duty-rosters/on-duty?date=2027-01-19").body(), "staffNo").contains("T09"));
        wrong("POST", "edu/duty-rosters/TOD/swap", swap.formatted("T09", tuesday.getLast()));
        var weekly = created("edu/duty-rosters", "{'code':'WEEKLY','name':'Weekly','termCode':'T1','teachersPerSlot':4,'slotLength':'Week'}").body().path("slots");
        assertEquals("2027-01-06 2027-01-10", fields(weekly.get(0), "from", "to")); // Wednesday to Sunday
        assertEquals("2027-04-04", weekly.get(weekly.size() - 1).path("to").asString());
        wrong("POST", "edu/duty-rosters", "{'code':'X','name':'Too many','termCode':'T1','teachersPerSlot':5,'slotLength':'Day'}");
        assertEquals(10, report("duty_roster", "'roster':'TOD'").size());
    }

    private static void noClashes(JsonNode lessons) {
        var streams = new HashSet<String>();
        var teachers = new HashSet<String>();
        for (var l : rows(lessons)) {
            assertTrue(streams.add(fields(l, "day", "period", "streamCode")), l.toString());
            assertTrue(teachers.add(fields(l, "day", "period", "staffNo")), l.toString());
        }
    }

    private static String timetable(String code, String requirements, String more) {
        return "{'code':'" + code + "','name':'Lessons','termCode':'T1','daysPerWeek':5,'periodsPerDay':4,'maxSubjectPerDay':2,'teacherMaxPerDay':0,'requirements':" + requirements + more + "}";
    }

    private void timetable() throws Exception {
        wrong("POST", "edu/timetables", timetable("BAD", "[{'streamCode':'G7E','subjectCode':'MATH','lessonsPerWeek':3}]", "")); // nobody teaches it
        wrong("POST", "edu/timetables", timetable("BAD", "[]", ""));
        var week = created("edu/timetables", timetable("WEEK", LESSONS, ",'unavailable':[{'staffNo':'T01','day':5},{'staffNo':'T03','day':1,'period':1}]")).body();
        assertTrue(week.path("unplaced").isEmpty());
        var lessons = rows(week.path("lessons"));
        assertEquals(30, lessons.size());
        noClashes(week.path("lessons"));
        assertTrue(lessons.stream().noneMatch(l -> List.of("T01 5").contains(fields(l, "staffNo", "day")) || fields(l, "staffNo", "day", "period").equals("T03 1 1")));
        assertEquals(8, get("edu/timetables/WEEK?department=sciences&teacher=T03").body().path("lessons").size());
        assertEquals(15, get("edu/timetables/WEEK?stream=G6W").body().path("lessons").size());
        assertEquals(30, get("edu/timetables/WEEK?grade=G6").body().path("lessons").size());

        var maths = lessons.stream().filter(l -> fields(l, "streamCode", "staffNo").equals("G6E T01")).findFirst().orElseThrow();
        var at = "{'streamCode':'G6E','day':" + fields(maths, "day") + ",'period':" + fields(maths, "period") + ",'toDay':%s,'toPeriod':%s}";
        wrong("POST", "edu/timetables/WEEK/move", at.formatted("5", "1")); // Mary is off on Friday
        var swapped = false;
        for (var other : lessons.stream().filter(l -> fields(l, "streamCode").equals("G6E") && !fields(l, "day").equals(fields(maths, "day"))).toList()) {
            var moved = send("maker", "POST", "edu/timetables/WEEK/move", at.formatted(fields(other, "day"), fields(other, "period")));
            if (moved.status() == 200) {
                noClashes(moved.body().path("lessons"));
                var there = rows(moved.body().path("lessons")).stream().filter(l -> fields(l, "streamCode", "day", "period").equals(fields(maths, "streamCode", "day", "period"))).findFirst();
                assertEquals(fields(other, "subjectCode"), fields(there.orElseThrow(), "subjectCode"));
                swapped = true;
                break;
            }
        }
        assertTrue(swapped);
        var another = post(200, "edu/timetables/WEEK/generate", "{'seed':7}").body();
        assertEquals("30 0", another.path("lessons").size() + " " + another.path("unplaced").size());
        noClashes(another.path("lessons"));
    }

    private void byHand() throws Exception {
        var empty = created("edu/timetables", timetable("HAND", "[{'streamCode':'G6E','subjectCode':'MATH','lessonsPerWeek':3}]", ",'autoGenerate':false")).body();
        assertEquals("0 " + List.of("3"), empty.path("lessons").size() + " " + each(empty.path("unplaced"), "lessons"));
        var lesson = "{'streamCode':'%s','subjectCode':'%s','day':1,'period':1}";
        post(200, "edu/timetables/HAND/lessons", lesson.formatted("G6E", "MATH"));
        wrong("POST", "edu/timetables/HAND/lessons", lesson.formatted("G6W", "MATH")); // Mary is busy
        wrong("POST", "edu/timetables/HAND/lessons", lesson.formatted("G6E", "ENG")); // so is East
        post(200, "edu/timetables/HAND/lessons", lesson.formatted("G6W", "SCI")); // not required, still allowed
        var filled = post(200, "edu/timetables/HAND/generate", "{'keepExisting':true}").body();
        assertEquals("4 0", filled.path("lessons").size() + " " + filled.path("unplaced").size());
        assertTrue(rows(filled.path("lessons")).stream().anyMatch(l -> fields(l, "streamCode", "day", "period", "subjectCode").equals("G6E 1 1 MATH")));
        assertEquals(3, expect(200, "maker", "DELETE", "edu/timetables/HAND/lessons/G6W/1/1", null).body().path("lessons").size());
    }

    /** A teacher sees their own week once it is published, and who covers for them. */
    private void cover() throws Exception {
        refused(422, "edu.not_published", teacher, "GET", "edu/timetables/WEEK/mine", null);
        post(200, "edu/timetables/WEEK/publish", null);
        refused(422, "edu.timetable_published", "maker", "POST", "edu/timetables/WEEK/generate", "{}");
        assertEquals(List.of("WEEK"), each(expect(200, teacher, "GET", "edu/timetables", null).body(), "code")); // not the draft
        var mine = expect(200, teacher, "GET", "edu/timetables/WEEK/mine", null).body();
        assertEquals("T02 John K 5", fields(mine, "staffNo", "teacherName") + " " + mine.path("lessons").size());
        var monday = "2027-01-11";
        var all = rows(get("edu/timetables/WEEK").body().path("lessons"));
        var plan = "{'staffNo':'T03','from':'" + monday + "','to':'2027-01-15'}";
        var covers = post(200, "edu/timetables/WEEK/cover", plan).body();
        assertEquals(8, covers.size());
        for (var c : rows(covers)) {
            assertTrue(c.path("coverStaffNo").isNull() || all.stream().noneMatch(l -> fields(l, "period", "staffNo").equals(fields(c, "period", "coverStaffNo"))
                && plain(l.path("day")).equals(String.valueOf(java.time.LocalDate.parse(c.path("date").asString()).getDayOfWeek().getValue()))), c.toString());
        }
        assertEquals(8, post(200, "edu/timetables/WEEK/cover", plan).body().size()); // again: replaced, not doubled
        assertEquals("8", scalar("SELECT COUNT(*) FROM edu.lesson_covers"));
        var johns = rows(covers).stream().filter(c -> "T02".equals(c.path("coverStaffNo").asString())).findFirst().orElseThrow().path("date").asString();
        assertFalse(expect(200, teacher, "GET", "edu/timetables/WEEK/mine?date=" + johns, null).body().path("covering").isEmpty());
        wrong("POST", "edu/timetables/WEEK/cover", "{'staffNo':'T03','from':'2027-01-11','to':'2027-03-15'}"); // 64 days
        assertEquals(12, report("timetable", "'timetable':'WEEK','teacher':'T01'").size());
        refused(403, "edu.not_class_teacher", teacher, "POST", "edu/attendance", "{'streamCode':'G6E','date':'2026-01-05','marks':[{'admissionNo':'A1','status':'Present'}]}");
        assertEquals(4, report("attendance", "'term':'T1'").stream().filter(r -> r.get(3).equals("0")).count() - 1); // nobody marked yet; one has left
    }

    private void setupCorrected() throws Exception {
        wrong("PUT", "edu/terms/t1", "{'name':'Term 1','startDate':'2027-03-01','endDate':'2027-04-04'}"); // CAT 1 was before
        assertEquals("2027-04-09", put(200, "edu/terms/t1", "{'name':'Term 1','startDate':'2027-01-06','endDate':'2027-04-09'}").text("endDate"));
        refused(409, "edu.exists", "maker", "PUT", "edu/streams/G6E", "{'name':'West','isActive':true}");
        assertEquals(2, put(200, "edu/grades/G6", "{'name':'Class 6','level':6,'isActive':true}").body().path("streams").size());
        assertEquals("false", put(200, "edu/streams/G6W", "{'name':'West','isActive':false}").text("isActive"));
        refused(404, "edu.not_found", "maker", "POST", "edu/students/A1/move", "{'year':2027,'streamCode':'G6W'}"); // takes nobody now
        put(200, "edu/streams/G6W", "{'name':'West','isActive':true}");
        var none = expect(200, teacher, "GET", "edu/choices", null).body();
        assertEquals("true 0 0 0", fields(none, "feesReady") + " " + none.path("users").size() + " " + none.path("campuses").size() + " " + none.path("incomeAccounts").size());
        refused(403, "auth.permission_required", teacher, "POST", "edu/fees/bill", "{'termCode':'T1'}");
    }

    private void promotion() throws Exception {
        admit("C1", "G7E", 2027, "2027-01-06", "Faith", "Njeri", "F");
        post(200, "edu/students/A2/leave", "{'status':'Left','on':'2027-06-01'}");
        wrong("POST", "edu/students/A2/leave", "{'status':'Left','on':'2027-06-01'}");
        var up = post(200, "edu/students/promote", "{'fromYear':2027}").body();
        assertEquals("2028 1 1 " + List.of("B1", "B2"), fields(up, "toYear", "promoted", "graduated") + " " + rows(up.path("unplaced")).stream().map(JsonNode::asString).toList());
        assertEquals("G7E 2028", fields(get("edu/students/A1").body(), "streamCode", "year"));
        assertEquals("Graduated", get("edu/students/C1").text("status"));
        assertEquals("0 0", fields(post(200, "edu/students/promote", "{'fromYear':2027}").body(), "promoted", "graduated"));
    }
}
