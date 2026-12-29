package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.found;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Results of an exam or a combination: merit lists and slips, with positions among the whole grade whoever is looking. */
@Service
@Transactional(readOnly = true)
public class ResultService {

    private final Store store;
    private final SchoolRecords records;
    private final Live<EducationOptions> options;

    ResultService(Store store, SchoolRecords records, Live<EducationOptions> options) {
        this.store = store;
        this.records = records;
        this.options = options;
    }

    /** An exam or a combination, as weighted exams. termId: null for a whole year. */
    record Source(String code, String name, int year, UUID termId, String scaleCode, List<ResultsEngine.Part> parts, boolean published, LocalDate date) { }

    /** The results of one grade, with what is needed to label them. */
    record GradeResults(Source source, Grade grade, GradingScale scale, Map<UUID, ClassStream> streams, Map<UUID, Subject> subjects, Map<UUID, Student> students, List<TeachingAssignment> teachers,
                        List<ResultsEngine.StudentResult> results) {

        /** Null when nobody does; subject null: the class teacher. */
        TeachingAssignment teacher(UUID stream, UUID subject) { return SchoolRecords.teacherOf(teachers, stream, subject); }

        String teacherName(UUID stream, UUID subject) {
            var teacher = teacher(stream, subject);
            return teacher == null ? null : teacher.getTeacherName();
        }

        BigDecimal mean() { return ResultsEngine.mean(results.stream().map(ResultsEngine.StudentResult::mean).toList()); }
    }

    public List<ResultRowDto> results(String source, String gradeCode, String streamCode) {
        var r = compute(source, records.grade(gradeCode));
        return r.results().stream().filter(x -> {
            var stream = r.streams().get(x.streamId());
            return (streamCode == null || stream.getCode().equals(code(streamCode))) && SchoolRecords.seen(stream);
        }).map(x -> {
            var student = r.students().get(x.studentId());
            return new ResultRowDto(x.gradePosition(), x.gradeCount(), x.streamPosition(), x.streamCount(), student.getAdmissionNo(), student.fullName(), r.streams().get(x.streamId()).getCode(),
                x.subjects().size(), x.total(), x.mean(), x.band().getGrade(), x.meanPoints());
        }).toList();
    }

    public ResultSlipDto slip(String sourceCode, String admissionNo) {
        var source = source(sourceCode);
        var student = records.student(admissionNo);
        var what = student.getAdmissionNo() + " " + source.code();
        var stream = records.streamOf(student, source.year());
        found(SchoolRecords.seen(stream) ? stream : null, "Result", what);
        var grade = store.find(Grade.class, stream.getGradeId());
        var r = compute(source, grade);
        var mine = found(r.results().stream().filter(x -> x.studentId().equals(student.getId())).findFirst().orElse(null), "Result", what);
        var subjects = mine.subjects().stream().map(s -> {
            var subject = r.subjects().get(s.subjectId());
            return new SlipSubjectDto(subject.getCode(), subject.getName(), s.score(), s.band().getGrade(), s.band().getPoints(), s.band().getRemark(), s.streamPosition(), s.gradePosition(),
                r.teacherName(stream.getId(), s.subjectId()));
        }).sorted(Comparator.comparing(SlipSubjectDto::subjectCode)).toList();
        return new ResultSlipDto(source.code(), source.name(), source.year(), source.termId() == null ? null : store.find(Term.class, source.termId()).getCode(), student.getAdmissionNo(),
            student.fullName(), grade.getName(), stream.getName(), r.teacherName(stream.getId(), null), subjects, mine.total(), mine.mean(), mine.band().getGrade(), mine.meanPoints(),
            mine.band().getRemark(), mine.streamPosition(), mine.streamCount(), mine.gradePosition(), mine.gradeCount());
    }

    /** Before they are published only exam managers see results. */
    Source source(String wanted) {
        var source = found(findSource(wanted), "Exam or combination", wanted);
        if (!source.published() && !CurrentUser.get().has(ExamService.MANAGE)) {
            throw EduErrors.notPublished(source.code()).toException();
        }
        return source;
    }

    private Source findSource(String wanted) {
        var exam = records.find(Exam.class, wanted);
        if (exam != null) {
            return of(exam);
        }
        var combination = records.find(Combination.class, wanted);
        return combination == null ? null : of(combination);
    }

    private static Source of(Exam e) {
        return new Source(e.getCode(), e.getName(), e.getYear(), e.getTermId(), e.getScaleCode(), List.of(new ResultsEngine.Part(e.getId(), BigDecimal.valueOf(100), e.getOutOf())), e.isPublished(),
            e.getSatOn());
    }

    private Source of(Combination c) {
        var exams = records.among(Exam.class, c.getParts().stream().map(CombinationPart::getExamId));
        return new Source(c.getCode(), c.getName(), c.getYear(), c.getTermId(), c.getScaleCode(),
            c.getParts().stream().map(p -> new ResultsEngine.Part(p.getExamId(), p.getWeight(), exams.get(p.getExamId()).getOutOf())).toList(), exams.values().stream().allMatch(Exam::isPublished),
            exams.values().stream().map(Exam::getSatOn).max(Comparator.naturalOrder()).orElseThrow());
    }

    /** The published exams and combinations of a year by date; a combination has the date of its last exam. */
    List<Source> publishedIn(int year) {
        return Stream.concat(store.list(Exam.class, "select e from Exam e where e.year = ?1", year).stream().map(ResultService::of),
                store.list(Combination.class, "select c from Combination c where c.year = ?1", year).stream().map(this::of)).filter(Source::published)
            .sorted(Comparator.comparing(Source::date).thenComparing(s -> s.parts().size()).thenComparing(Source::code)).toList();
    }

    GradeResults compute(String sourceCode, Grade grade) { return compute(source(sourceCode), grade); }

    GradeResults compute(Source source, Grade grade) {
        var scale = records.scale(source.scaleCode());
        var streams = records.all(ClassStream.class).values().stream().filter(s -> s.getGradeId().equals(grade.getId())).collect(Collectors.toMap(ClassStream::getId, s -> s));
        var streamOf = records.enrolments(source.year()).stream().filter(e -> streams.containsKey(e.getStreamId())).collect(Collectors.toMap(Enrolment::getStudentId, Enrolment::getStreamId));
        var marks = store.list(Mark.class, "select m from Mark m where m.examId in ?1 and m.studentId in ?2 order by m.id", source.parts().stream().map(ResultsEngine.Part::examId).toList(),
            List.copyOf(streamOf.keySet()));
        var results = ResultsEngine.rank(ResultsEngine.combine(source.parts(), marks), streamOf, scale, options.get().rankBy());
        return new GradeResults(source, grade, scale, streams, records.all(Subject.class), records.among(Student.class, results.stream().map(ResultsEngine.StudentResult::studentId)),
            records.teachers(source.year()), results);
    }
}
