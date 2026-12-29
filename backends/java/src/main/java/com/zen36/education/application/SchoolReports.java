package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.found;
import static com.zen36.education.application.SchoolRecords.sum;
import static com.zen36.infrastructure.reports.ReportDataset.row;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.date;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.number;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportColumn.text;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.needed;
import static com.zen36.infrastructure.reports.ReportDefinition.ReportParameter.of;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.application.ResultService.GradeResults;
import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition.ReportColumn;
import com.zen36.infrastructure.reports.ReportDefinition.ReportParameter;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Transactional;

/** Merit lists, how streams, subjects and teachers did, trends, duty rosters, timetables, boarding and attendance. */
@Component
@Transactional(readOnly = true)
class SchoolReports implements ReportSource {

    private static final String PERMISSION = "edu.reports.view";
    private static final String NOBODY = "(not assigned)";
    private static final ReportParameter SOURCE = needed("source", "Exam or combination", ParameterType.Text);
    private static final ReportParameter GRADE = needed("grade", "Grade", ParameterType.Text);
    private static final ReportParameter YEAR = needed("year", "Year", ParameterType.Number);
    private static final List<ReportDefinition> REPORTS = List.of(
        new ReportDefinition("edu.merit_list", "Merit list", "edu", PERMISSION, "Students of a grade by position, with stream position.", List.of(SOURCE, GRADE, of("stream", "Stream", ParameterType.Text)),
            List.of(number("gradePosition", "Pos"), number("streamPosition", "Stream pos"), text("admissionNo", "Adm no"), text("name", "Name"), text("stream", "Stream"),
                number("subjects", "Subjects"), number("total", "Total"), number("mean", "Mean"), text("grade", "Grade"), number("points", "Points"))),
        new ReportDefinition("edu.stream_ranking", "Stream ranking", "edu", PERMISSION, "Streams of a grade by mean score: rank 1 is the leading stream.", List.of(SOURCE, GRADE),
            List.of(number("rank", "Rank"), text("stream", "Stream"), text("classTeacher", "Class teacher"), number("students", "Students"), number("mean", "Mean"),
                text("grade", "Grade"), number("deviation", "vs grade mean"))),
        new ReportDefinition("edu.subject_analysis", "Subject analysis", "edu", PERMISSION, "Each subject in each stream, ranked among the grade's streams.", List.of(SOURCE, GRADE),
            List.of(text("subject", "Subject"), text("stream", "Stream"), text("teacher", "Teacher"), number("entries", "Entries"), number("mean", "Mean"),
                text("grade", "Grade"), number("rank", "Rank"), number("gradeMean", "Grade mean"), number("deviation", "Deviation"))),
        new ReportDefinition("edu.teacher_performance", "Subject teacher performance", "edu", PERMISSION, "Each teacher per subject: mean across the streams they teach, against the grade's subject mean.", List.of(SOURCE, of("grade", "Grade", ParameterType.Text)),
            List.of(text("gradeCode", "Grade"), text("subject", "Subject"), text("teacher", "Teacher"), text("staffNo", "Staff no"), text("streams", "Streams"),
                number("entries", "Entries"), number("mean", "Mean"), text("grade", "Grade"), number("deviation", "vs grade subject mean"), number("rank", "Rank in subject"))),
        new ReportDefinition("edu.class_teacher_performance", "Class teacher performance", "edu", PERMISSION, "Each class teacher by their stream's mean, ranked in the grade.", List.of(SOURCE, of("grade", "Grade", ParameterType.Text)),
            List.of(text("gradeCode", "Grade"), number("rank", "Rank"), text("stream", "Stream"), text("classTeacher", "Class teacher"), number("students", "Students"),
                number("mean", "Mean"), text("grade", "Grade"))),
        new ReportDefinition("edu.grade_trend", "Grade trend", "edu", PERMISSION, "A grade's mean and leading stream for each published exam and combination of the year.", List.of(GRADE, YEAR),
            List.of(text("source", "Exam / combination"), date("date", "Date"), number("students", "Students"), number("mean", "Mean"), text("grade", "Grade"),
                text("leadingStream", "Leading stream"), number("leadingMean", "Its mean"), number("change", "Change"))),
        new ReportDefinition("edu.student_trend", "Student trend", "edu", PERMISSION, "One student's mean and positions for each published exam and combination of the year.", List.of(needed("admissionNo", "Admission no", ParameterType.Text), YEAR),
            List.of(text("source", "Exam / combination"), date("date", "Date"), number("mean", "Mean"), text("grade", "Grade"), number("streamPosition", "Stream pos"),
                number("streamCount", "Of"), number("gradePosition", "Grade pos"), number("gradeCount", "Of"), number("change", "Change"))),
        new ReportDefinition("edu.duty_roster", "Teacher on duty roster", "edu", PERMISSION, "Who is on duty in each slot of a roster.", List.of(needed("roster", "Roster", ParameterType.Text)),
            List.of(date("from", "From"), date("to", "To"), text("teachers", "Teachers on duty"))),
        new ReportDefinition("edu.timetable", "Timetable", "edu", PERMISSION, "Lessons of a timetable by day and period, for a stream, grade, department or teacher.", List.of(needed("timetable", "Timetable", ParameterType.Text), of("stream", "Stream", ParameterType.Text), of("grade", "Grade", ParameterType.Text), of("department", "Department", ParameterType.Text), of("teacher", "Teacher staff no", ParameterType.Text)),
            List.of(number("day", "Day"), number("period", "Period"), text("stream", "Stream"), text("subject", "Subject"), text("teacher", "Teacher"))),
        new ReportDefinition("edu.boarding_list", "Boarding list", "edu", PERMISSION, "Boarders of a term by dormitory and bed.", List.of(needed("term", "Term", ParameterType.Text), of("dormitory", "Dormitory", ParameterType.Text)),
            List.of(text("dormitory", "Dormitory"), text("bed", "Bed"), text("admissionNo", "Adm no"), text("name", "Name"), text("gender", "Gender"))),
        new ReportDefinition("edu.attendance", "Attendance", "edu", PERMISSION, "Days present, late, absent and excused per student in a term, lowest attendance first (students with no register yet last).", List.of(needed("term", "Term", ParameterType.Text), of("stream", "Stream", ParameterType.Text)),
            List.of(text("stream", "Stream"), text("admissionNo", "Adm no"), text("name", "Name"), number("days", "Days"), number("present", "Present"),
                number("late", "Late"), number("absent", "Absent"), number("excused", "Excused"), number("rate", "Attendance %"))));

    private final Store store;
    private final SchoolRecords records;
    private final ResultService results;
    private final DutyService duty;
    private final BoardingService boarding;
    private final TimetableService timetables;
    private final RegisterService registers;

    SchoolReports(Store store, SchoolRecords records, ResultService results, DutyService duty, BoardingService boarding, TimetableService timetables, RegisterService registers) {
        this.store = store;
        this.records = records;
        this.results = results;
        this.duty = duty;
        this.boarding = boarding;
        this.timetables = timetables;
        this.registers = registers;
    }

    @Override
    public List<ReportDefinition> reports() { return REPORTS; }

    @Override
    public ReportDataset run(String code, ReportArgs args) {
        return switch (code) {
            case "edu.merit_list" -> perGrade(args, r -> meritList(r, args.text("stream")));
            case "edu.stream_ranking" -> perGrade(args, SchoolReports::streamRanking);
            case "edu.subject_analysis" -> perGrade(args, SchoolReports::subjectAnalysis);
            case "edu.teacher_performance" -> perGrade(args, SchoolReports::teacherPerformance);
            case "edu.class_teacher_performance" -> perGrade(args, SchoolReports::classTeachers);
            case "edu.grade_trend" -> gradeTrend(records.grade(args.text("grade")), args.number("year").intValue());
            case "edu.student_trend" -> studentTrend(records.student(args.text("admissionNo")), args.number("year").intValue());
            case "edu.duty_roster" -> dutyRoster(duty.getRoster(args.text("roster")));
            case "edu.timetable" -> timetable(timetables.get(args.text("timetable"),
                new TimetableService.Filter(args.text("stream"), args.text("grade"), args.text("department"), args.text("teacher"), null, null)));
            case "edu.boarding_list" -> boardingList(boarding.listBoarders(args.text("term"), args.text("dormitory")));
            default -> attendance(registers.summary(args.text("term"), args.text("stream"), null));
        };
    }

    /** One grade, or all of them. */
    private ReportDataset perGrade(ReportArgs args, Function<GradeResults, Stream<List<Object>>> rows) {
        var grades = args.text("grade") == null ? store.list(Grade.class, "select g from Grade g order by g.level, g.id") : List.of(records.grade(args.text("grade")));
        return ReportDataset.of(grades.stream().flatMap(g -> rows.apply(results.compute(args.text("source"), g))));
    }

    private static Stream<List<Object>> meritList(GradeResults r, String stream) {
        return r.results().stream().filter(x -> stream == null || r.streams().get(x.streamId()).getCode().equals(code(stream))).map(x -> {
            var student = r.students().get(x.studentId());
            return row(x.gradePosition(), x.streamPosition(), student.getAdmissionNo(), student.fullName(), r.streams().get(x.streamId()).getName(), x.subjects().size(), x.total(), x.mean(),
                x.band().getGrade(), x.meanPoints());
        });
    }

    private static Stream<List<Object>> streamRanking(GradeResults r) {
        return ResultsEngine.streams(r.results(), r.scale()).stream().map(s -> row(s.rank(), r.streams().get(s.streamId()).getName(), r.teacherName(s.streamId(), null), s.students(), s.mean(),
            s.grade(), s.mean().subtract(r.mean())));
    }

    private static Stream<List<Object>> subjectAnalysis(GradeResults r) {
        return ResultsEngine.subjects(r.results(), r.scale()).stream().sorted(Comparator.comparing((ResultsEngine.SubjectStat s) -> r.subjects().get(s.subjectId()).getCode())
            .thenComparing(ResultsEngine.SubjectStat::rank)).map(s -> row(r.subjects().get(s.subjectId()).getName(), r.streams().get(s.streamId()).getName(), r.teacherName(s.streamId(), s.subjectId()),
                s.entries(), s.mean(), s.grade(), s.rank(), s.gradeMean(), s.mean().subtract(s.gradeMean())));
    }

    /** staffNo: null for the streams without a teacher. */
    private record Teaching(UUID subjectId, String staffNo) { }

    private record Performance(Subject subject, TeachingAssignment teacher, String streams, int entries, BigDecimal mean, BigDecimal deviation) { }

    /** A teacher of two streams in a subject is judged on all their students together. */
    private static Stream<List<Object>> teacherPerformance(GradeResults r) {
        var rows = ResultsEngine.subjects(r.results(), r.scale()).stream().collect(Collectors.groupingBy(s -> {
            var teacher = r.teacher(s.streamId(), s.subjectId());
            return new Teaching(s.subjectId(), teacher == null ? null : teacher.getStaffNo());
        }, LinkedHashMap::new, Collectors.toList())).entrySet().stream().map(e -> performance(r, e.getKey(), e.getValue())).toList();
        return rows.stream().sorted(Comparator.comparing((Performance p) -> p.subject().getCode()).thenComparing(Performance::mean, Comparator.reverseOrder())).map(p ->
            row(r.grade().getCode(), p.subject().getName(), p.teacher() == null ? NOBODY : p.teacher().getTeacherName(), p.teacher() == null ? null : p.teacher().getStaffNo(), p.streams(), p.entries(),
                p.mean(), r.scale().bandOf(p.mean()).getGrade(), p.deviation(), 1 + rows.stream().filter(o -> o.subject() == p.subject() && o.mean().compareTo(p.mean()) > 0).count()));
    }

    private static Performance performance(GradeResults r, Teaching of, List<ResultsEngine.SubjectStat> stats) {
        var entries = stats.stream().mapToInt(ResultsEngine.SubjectStat::entries).sum();
        var mean = sum(stats.stream().map(s -> s.mean().multiply(BigDecimal.valueOf(s.entries())))).divide(BigDecimal.valueOf(entries), 2, RoundingMode.HALF_UP);
        return new Performance(r.subjects().get(of.subjectId()), r.teacher(stats.getFirst().streamId(), of.subjectId()),
            stats.stream().map(s -> r.streams().get(s.streamId()).getName()).sorted().collect(Collectors.joining(", ")), entries, mean, mean.subtract(stats.getFirst().gradeMean()));
    }

    private static Stream<List<Object>> classTeachers(GradeResults r) {
        return ResultsEngine.streams(r.results(), r.scale()).stream().map(s -> {
            var teacher = r.teacherName(s.streamId(), null);
            return row(r.grade().getCode(), s.rank(), r.streams().get(s.streamId()).getName(), teacher == null ? NOBODY : teacher, s.students(), s.mean(), s.grade());
        });
    }

    private ReportDataset gradeTrend(Grade grade, int year) {
        var rows = new ArrayList<List<Object>>();
        BigDecimal previous = null;
        for (var source : results.publishedIn(year)) {
            var r = results.compute(source, grade);
            if (r.results().isEmpty()) {
                continue;
            }
            var mean = r.mean();
            var lead = ResultsEngine.streams(r.results(), r.scale()).getFirst();
            rows.add(row(source.name(), source.date(), r.results().size(), mean, r.scale().bandOf(mean).getGrade(), r.streams().get(lead.streamId()).getName(), lead.mean(), change(mean, previous)));
            previous = mean;
        }
        return ReportDataset.of(rows.stream());
    }

    private ReportDataset studentTrend(Student student, int year) {
        var stream = found(records.streamOf(student, year), "Enrolment", student.getAdmissionNo() + " " + year);
        var grade = store.find(Grade.class, stream.getGradeId());
        var rows = new ArrayList<List<Object>>();
        BigDecimal previous = null;
        for (var source : results.publishedIn(year)) {
            var mine = results.compute(source, grade).results().stream().filter(x -> x.studentId().equals(student.getId())).findFirst();
            if (mine.isPresent()) {
                var x = mine.get();
                rows.add(row(source.name(), source.date(), x.mean(), x.band().getGrade(), x.streamPosition(), x.streamCount(), x.gradePosition(), x.gradeCount(), change(x.mean(), previous)));
                previous = x.mean();
            }
        }
        return ReportDataset.of(rows.stream());
    }

    /** Null for the first. */
    private static BigDecimal change(BigDecimal mean, BigDecimal previous) { return previous == null ? null : mean.subtract(previous); }

    private static ReportDataset dutyRoster(DutyRosterDto roster) {
        var data = ReportDataset.of(roster.slots().stream().map(s -> row(s.from(), s.to(), s.teachers().stream().map(DutyTeacherInput::name).collect(Collectors.joining(", ")))));
        return roster.shortSlots().isEmpty() ? data : data.withNotes(roster.shortSlots().size() + " slot(s) short of teachers");
    }

    private static ReportDataset timetable(TimetableDto t) {
        return ReportDataset.of(t.lessons().stream().sorted(Comparator.comparing(LessonDto::day).thenComparing(LessonDto::period).thenComparing(LessonDto::streamCode))
            .map(l -> row(l.day(), l.period(), l.streamCode(), l.subjectCode(), l.teacherName())));
    }

    private static ReportDataset boardingList(List<BoarderDto> boarders) {
        return ReportDataset.of(boarders.stream().map(b -> row(b.dormitoryName(), b.bedNo(), b.admissionNo(), b.name(), b.gender()))).withTotals(null, null, null, boarders.size() + " boarders", null);
    }

    /** The lowest first; those without a register yet last. */
    private static ReportDataset attendance(List<AttendanceSummaryDto> students) {
        return ReportDataset.of(students.stream().sorted(Comparator.comparing((AttendanceSummaryDto a) -> a.days() == 0).thenComparing(AttendanceSummaryDto::rate)
            .thenComparing(AttendanceSummaryDto::admissionNo)).map(a -> row(a.streamCode(), a.admissionNo(), a.name(), a.days(), a.present(), a.late(), a.absent(), a.excused(), a.rate())));
    }
}
