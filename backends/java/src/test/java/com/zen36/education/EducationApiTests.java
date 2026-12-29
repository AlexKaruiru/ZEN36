package com.zen36.education;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertFalse;
import static org.junit.jupiter.api.Assertions.assertNull;
import static org.junit.jupiter.api.Assertions.assertTrue;

import com.zen36.sharedkernel.BusinessTime;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.List;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.TestPropertySource;

/** The .NET story of a school term on the Java backend: admission, a bed, fees, an exam, a timetable, the register, and what the database keeps. */
@TestPropertySource(properties = {"zen36.licensing.enabled-modules=fin,edu", "zen36.education.currency-code=KES", "zen36.education.receivable-account-code=1100"})
class EducationApiTests extends SchoolTest {

    private static final LocalDate TODAY = BusinessTime.today();
    private static final int YEAR = TODAY.getYear();
    private static final String TERM = "{'name':'Third term','startDate':'" + YEAR + "-01-01','endDate':'" + YEAR + "-12-31'}";

    @Test
    void schoolTermFromAdmissionToFeesResultsAndAttendance() throws Exception {
        money();
        setup();
        boarding();
        fees();
        exam();
        corrections();
        timetablesAndRosters();
        register();
        exeat();
        kept();
    }

    private void setup() throws Exception {
        created("edu/terms", "{'code':'t3','year':" + YEAR + ",'number':3,'name':'Term 3','startDate':'" + YEAR + "-01-01','endDate':'" + YEAR + "-12-31'}");
        refused(409, "edu.exists", "maker", "POST", "edu/terms", "{'code':'T4','year':" + YEAR + ",'number':3,'name':'Again','startDate':'" + YEAR + "-01-01','endDate':'" + YEAR + "-12-31'}");
        created("edu/grades", "{'code':'G7','name':'Grade 7','level':7}");
        created("edu/streams", "{'code':'7E','gradeCode':'G7','name':'7 East'}");
        created("edu/streams", "{'code':'7W','gradeCode':'G7','name':'7 West'}");
        refused(404, "edu.not_found", "maker", "POST", "edu/streams", "{'code':'8W','gradeCode':'G8','name':'8 West'}");
        created("edu/subjects", "{'code':'MAT','name':'Mathematics','department':'Sciences'}");
        created("edu/subjects", "{'code':'ENG','name':'English','department':'Languages'}");
        admit("A001", "7E", YEAR, TODAY.toString(), "Amina", "Hassan", "F");
        admit("A002", "7E", YEAR, TODAY.toString(), "Brian", "Kip", "M");
        admit("A003", "7W", YEAR, TODAY.toString(), "Carol", "Njeri", "F");
        refused(409, "edu.exists", "maker", "POST", "edu/students", "{'admissionNo':'a001','streamCode':'7W','year':" + YEAR + ",'admittedOn':'" + TODAY + "','firstName':'Dup','lastName':'Licate'}");
        wrong("POST", "edu/students", "{'admissionNo':'A009','streamCode':'7W','year':" + (YEAR + 3) + ",'admittedOn':'" + TODAY + "','firstName':'Too','lastName':'Late'}");
        assertEquals(List.of("A001", "A002"), each(get("edu/students?year=" + YEAR + "&stream=7e").body(), "admissionNo"));
        assertEquals("G7 7E SA001 Active", fields(get("edu/students/a001").body(), "gradeCode", "streamCode", "customerCode", "status"));
    }

    private void boarding() throws Exception {
        created("edu/boarding/dormitories", "{'code':'D1','name':'Elgon','gender':'F','capacity':1}");
        post(200, "edu/boarding/allocations", "{'admissionNo':'A001','termCode':'T3','dormitoryCode':'D1','bedNo':'1'}");
        wrong("POST", "edu/boarding/allocations", "{'admissionNo':'A003','termCode':'T3','dormitoryCode':'D1','bedNo':'2'}"); // full
    }

    /** Tuition for all, boarding for boarders, transport for who takes it; half off for A003. */
    private void fees() throws Exception {
        put(200, "edu/fees/structures", "{'termCode':'T3','gradeCode':'G7','lines':[{'description':'Tuition','incomeAccountCode':'4100','amount':20000},"
            + "{'description':'Boarding','incomeAccountCode':'4110','amount':15000,'boardersOnly':true},{'description':'Transport','incomeAccountCode':'4120','amount':5000,'optional':true}]}");
        put(200, "edu/fees/options", "{'termCode':'T3','admissionNo':'A002','items':['Transport']}");
        created("edu/fees/bursaries", "{'termCode':'T3','admissionNo':'A003','name':'County bursary','percent':50}");
        refused(409, "edu.exists", "maker", "POST", "edu/fees/bursaries", "{'termCode':'T3','admissionNo':'A003','name':'County bursary','percent':10}");
        var billed = post(200, "edu/fees/bill", "{'termCode':'T3'}");
        assertEquals("3 0 10000 []", fields(billed.body(), "billed", "alreadyBilled", "discount") + " " + billed.body().path("failed"));
        assertEquals("0 3", fields(post(200, "edu/fees/bill", "{'termCode':'T3'}").body(), "billed", "alreadyBilled"));
        assertEquals("SA001 35000", fields(get("edu/fees/statement/A001").body(), "customerCode", "billed"));
        assertEquals("25000 0", fields(get("edu/fees/statement/A002").body(), "billed", "discount"));
        assertEquals("10000 10000", fields(get("edu/fees/statement/A003").body(), "billed", "discount"));
        get("ledger/ar/customers/SA001");
        assertEquals("Term 3 fees - Carol Njeri (A003); bursary 10000.00 (County bursary)", scalar("SELECT description FROM ledger.ar_invoices WHERE reference = 'FEES-T3-A003'"));
    }

    private void exam() throws Exception {
        created("edu/grading-scales", "{'code':'STD','name':'Standard','bands':[{'min':80,'grade':'A','points':12,'remark':'Excellent'},{'min':60,'grade':'B','points':9,'remark':'Good'},"
            + "{'min':40,'grade':'C','points':6,'remark':'Fair'},{'min':0,'grade':'E','points':1,'remark':'Weak'}]}");
        wrong("POST", "edu/grading-scales", "{'code':'BAD','name':'No zero','bands':[{'min':80,'grade':'A','points':12}]}");
        created("edu/exams", "{'code':'MID1','name':'Mid term','termCode':'T3','satOn':'" + TODAY + "','outOf':100,'scaleCode':'STD'}");
        post(200, "edu/exams/MID1/marks", marks("MAT", "7E", "A001 90", "A002 55"));
        post(200, "edu/exams/MID1/marks", marks("ENG", "7E", "A001 70", "A002 65"));
        post(200, "edu/exams/MID1/marks", marks("MAT", "7W", "A003 85"));
        post(200, "edu/exams/MID1/marks", marks("ENG", "7W", "A003 81"));
        wrong("POST", "edu/exams/MID1/marks", marks("MAT", "7E", "A001 120"));
        var results = get("edu/results?source=MID1&grade=G7").body();
        assertEquals(List.of("A003", "A001", "A002"), each(results, "admissionNo"));
        assertEquals("83 A 12 166", fields(results.get(0), "mean", "meanGrade", "meanPoints", "total"));
        assertEquals("2 2 3 3 60 B", fields(get("edu/results/slip?source=MID1&admissionNo=A002").body(), "streamPosition", "streamCount", "gradePosition", "gradeCount", "mean", "meanGrade"));
        post(200, "edu/exams/MID1/publish", null);
        refused(422, "edu.exam_not_open", "maker", "POST", "edu/exams/MID1/marks", marks("MAT", "7E", "A002 95"));
        assertTrue(sqlRefused("UPDATE edu.marks SET score = 99"));
    }

    /** Lists and corrections for the screens; only what was never used can be removed. */
    private void corrections() throws Exception {
        assertEquals(List.of("4100", "4110", "4120"), each(get("edu/choices").body().path("incomeAccounts"), "code"));
        assertEquals(List.of("A001", "A002", "A003"), each(get("edu/fees/billed?term=T3").body(), "admissionNo"));
        assertEquals(List.of("true"), each(get("edu/fees/structures/list?term=T3").body(), "billed"));
        assertEquals(List.of("ENG", "MAT", "ENG", "MAT"), each(get("edu/exams/MID1").body().path("sheets"), "subjectCode"));
        assertEquals(List.of("90", "55"), each(get("edu/exams/MID1/marks?stream=7E&subject=MAT").body().path("students"), "score"));
        put(200, "edu/terms/T3", TERM);
        put(200, "edu/grades/G7", "{'name':'Grade seven','level':7,'isActive':true}");
        put(200, "edu/streams/7E", "{'name':'East','isActive':true}");
        put(200, "edu/subjects/ENG", "{'name':'English','department':'Languages','isActive':true}");
        created("edu/exams", "{'code':'CAT9','name':'Cat','termCode':'T3','satOn':'" + TODAY + "','outOf':30,'scaleCode':'STD'}");
        created("edu/combinations", "{'code':'TERM3','name':'Term 3','year':" + YEAR + ",'termCode':'T3','scaleCode':'STD','parts':[{'examCode':'MID1','weight':70},{'examCode':'CAT9','weight':30}]}");
        wrong("POST", "edu/combinations", "{'code':'BAD','name':'Not 100','year':" + YEAR + ",'scaleCode':'STD','parts':[{'examCode':'MID1','weight':70}]}");
        refused(409, "edu.exists", "maker", "POST", "edu/exams", "{'code':'TERM3','name':'Taken','termCode':'T3','satOn':'" + TODAY + "','outOf':30,'scaleCode':'STD'}");
        notRemoved("edu/exams/CAT9");
        notRemoved("edu/exams/MID1");
        removed("edu/combinations/TERM3");
        removed("edu/exams/CAT9");
        assertTrue(sqlRefused("DELETE FROM edu.exams WHERE code = 'MID1'"));
    }

    private void timetablesAndRosters() throws Exception {
        teacher(YEAR, "7E", "MAT", "T1", "Mary", null);
        for (var code : List.of("TT1", "TT2")) {
            created("edu/timetables", "{'code':'" + code + "','name':'" + code + "','termCode':'T3','daysPerWeek':5,'periodsPerDay':6,'maxSubjectPerDay':1,'teacherMaxPerDay':6,"
                + "'requirements':[{'streamCode':'7E','subjectCode':'MAT','lessonsPerWeek':5}],'unavailable':[{'staffNo':'T1','day':1,'period':1}]}");
        }
        post(200, "edu/timetables/TT2/publish", null);
        notRemoved("edu/timetables/TT2");
        removed("edu/timetables/TT1");
        assertEquals(List.of("5"), each(get("edu/timetables").body(), "lessons"));
        assertTrue(sqlRefused("DELETE FROM edu.timetable_requirements"));
        assertTrue(sqlRefused("DELETE FROM edu.timetables"));
        created("edu/terms", "{'code':'FAR','year':2099,'number':1,'name':'Far','startDate':'2099-01-05','endDate':'2099-04-03'}");
        for (var term : List.of("T3", "FAR")) {
            created("edu/duty-rosters", "{'code':'D-" + term + "','name':'Duty','termCode':'" + term + "','teachersPerSlot':1,'slotLength':'Week','teachers':[{'staffNo':'T1','name':'Mary'}]}");
        }
        notRemoved("edu/duty-rosters/D-T3");
        removed("edu/duty-rosters/D-FAR");
        assertEquals(List.of("D-T3"), each(get("edu/duty-rosters").body(), "code"));
    }

    private static String day(LocalDate date, String first, String second) {
        return "{'streamCode':'7E','date':'" + date + "','marks':[{'admissionNo':'A001','status':'" + first + "'},{'admissionNo':'A002','status':'" + second + "','note':'Bus'}]}";
    }

    private void register() throws Exception {
        var from = TODAY.minusDays(1).getYear() == YEAR ? TODAY.minusDays(1) : TODAY;
        post(200, "edu/attendance", day(from, "Present", "Late"));
        wrong("POST", "edu/attendance", day(TODAY.plusDays(1), "Present", "Late"));
        wrong("POST", "edu/attendance", "{'streamCode':'7E','date':'" + TODAY + "','marks':[{'admissionNo':'A003','status':'Present'}]}");
        assertEquals("1 0 0 0 1", fields(post(200, "edu/attendance", "{'streamCode':'7E','date':'" + TODAY + "','marks':[{'admissionNo':'A001','status':'Present'}]}").body(), "present", "absent",
            "late", "excused", "notMarked"));
        post(200, "edu/attendance", day(TODAY, "Present", "Excused"));
        assertEquals("1 1 0 0", fields(post(200, "edu/attendance", day(TODAY, "Present", "Absent")).body(), "present", "absent", "excused", "notMarked")); // again: changed, not doubled
        var brian = of(get("edu/attendance/summary?term=T3&stream=7E").body(), "admissionNo", "A002");
        assertEquals(from.equals(TODAY) ? "1 0 1 0" : "2 1 1 50", fields(brian, "days", "late", "absent", "rate"));
        assertEquals("[2]", scalar("SELECT '[' || a.status || ']' FROM edu.attendance_marks a JOIN edu.students s ON s.id = a.student_id WHERE s.admission_no = 'A002' AND a.date = '" + TODAY + "'"));
    }

    private void exeat() throws Exception {
        put(200, "edu/boarding/dormitories/D1", "{'capacity':40,'isActive':true}");
        var body = "{'admissionNo':'%s','expectedBack':'" + OffsetDateTime.now().plusDays(3).withNano(0) + "','reason':'Medical','collectedBy':'Mother'}";
        var exeat = created("edu/boarding/exeats", body.formatted("A001"));
        wrong("POST", "edu/boarding/exeats", body.formatted("A001")); // out already
        wrong("POST", "edu/boarding/exeats", body.formatted("A002")); // a day scholar
        assertEquals(List.of("false"), each(get("edu/boarding/exeats").body(), "overdue"));
        assertFalse(post(200, "edu/boarding/exeats/" + exeat.text("id") + "/return", null).body().path("returnedAt").isNull());
        wrong("POST", "edu/boarding/exeats/" + exeat.text("id") + "/return", null);
        assertTrue(get("edu/boarding/exeats").body().isEmpty());
    }

    private void kept() throws Exception {
        for (var sql : List.of("UPDATE edu.exeats SET reason = 'changed'", "UPDATE edu.dormitories SET code = 'D9'", "UPDATE edu.exams SET out_of = 50",
            "UPDATE edu.students SET admission_no = 'Z001' WHERE admission_no = 'A001'", "DELETE FROM edu.students WHERE admission_no = 'A003'", "UPDATE edu.fee_lines SET amount = 1",
            "DELETE FROM edu.fee_billings", "UPDATE edu.grade_bands SET points = 0")) {
            assertTrue(sqlRefused(sql), sql);
        }
        assertFalse(sqlRefused("UPDATE edu.subjects SET name = 'Maths' WHERE code = 'MAT'"));
        assertNull(scalar("SELECT invoice_number FROM edu.fee_billings WHERE invoice_number = ''"));
    }
}
