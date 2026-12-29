package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.found;
import static com.zen36.education.application.SchoolRecords.orNone;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Exams, their mark sheets, and combinations of exams. */
@Service
@Transactional
public class ExamService {

    static final String MANAGE = "edu.exams.manage";

    private final Store store;
    private final SchoolRecords records;

    ExamService(Store store, SchoolRecords records) {
        this.store = store;
        this.records = records;
    }

    private Exam exam(String code) { return found(records.find(Exam.class, code), "Exam", code); }

    /** For a change: marks and publishing wait for each other. */
    private Exam lockedExam(String code) { return store.lock(Exam.class, exam(code).getId()); }

    @Transactional(readOnly = true)
    public List<ExamDto> listExams(int year) { return store.list(Exam.class, "select e from Exam e where e.year = ?1 order by e.satOn, e.id", year).stream().map(this::dto).toList(); }

    public ExamDto createExam(CreateExamRequest r) {
        var term = records.term(r.termCode());
        records.scale(r.scaleCode());
        var exam = new Exam(r.code(), r.name(), term, r.satOn(), r.outOf(), r.scaleCode());
        var exists = EduErrors.exists("Exam", exam.getCode());
        if (records.find(Combination.class, exam.getCode()) != null) {
            throw exists.toException();
        }
        store.add(exam);
        store.flushOr(exists);
        return dto(exam);
    }

    /** Name, day and scale while it is not published; what it is out of is fixed. */
    public ExamDto changeExam(String code, ChangeExamRequest r) {
        var exam = lockedExam(code);
        records.scale(r.scaleCode());
        exam.change(r.name(), store.find(Term.class, exam.getTermId()), r.satOn(), r.scaleCode());
        return saved(exam);
    }

    /** Locks the marks and shows the results. */
    public ExamDto publish(String code) {
        var exam = lockedExam(code);
        exam.publish(CurrentUser.userName(), SchoolRecords.now());
        return saved(exam);
    }

    public ExamDto reopen(String code) {
        var exam = lockedExam(code);
        exam.reopen();
        return saved(exam);
    }

    private ExamDto saved(Exam exam) {
        store.flush();
        return dto(exam);
    }

    private ExamDto dto(Exam e) {
        return new ExamDto(e.getId(), e.getCode(), e.getName(), store.find(Term.class, e.getTermId()).getCode(), e.getYear(), e.getSatOn(), e.getOutOf(), e.getScaleCode(), e.isPublished(),
            e.getPublishedBy());
    }

    /** One made by mistake: without marks and in no combination. */
    public void removeExam(String code) {
        var exam = lockedExam(code);
        if (exam.isPublished() || store.first(Mark.class, "select m from Mark m where m.examId = ?1", exam.getId()) != null) {
            throw EduErrors.inUse("Exam " + exam.getCode() + " has marks").toException();
        }
        if (store.first(CombinationPart.class, "select p from CombinationPart p where p.examId = ?1", exam.getId()) != null) {
            throw EduErrors.inUse("Exam " + exam.getCode() + " is part of a combination").toException();
        }
        store.remove(exam);
        store.flush();
    }

    private record Sheet(UUID stream, UUID subject) { }

    /** The exam and its mark sheets: every subject taught in every stream that year, and any other with marks. */
    @Transactional(readOnly = true)
    public ExamDetailDto detail(String code) {
        var exam = exam(code);
        var streams = records.streams();
        var grades = records.all(Grade.class);
        var subjects = records.all(Subject.class);
        var streamOf = records.enrolments(exam.getYear()).stream().filter(e -> streams.containsKey(e.getStreamId())).collect(Collectors.toMap(Enrolment::getStudentId, Enrolment::getStreamId));
        var students = records.among(Student.class, streamOf.keySet().stream()).values().stream().filter(Student::isActive)
            .collect(Collectors.groupingBy(s -> streamOf.get(s.getId()), Collectors.counting()));
        var teachers = records.teachers(exam.getYear()).stream().filter(a -> a.getSubjectId() != null).toList();
        var entered = store.list(Mark.class, "select m from Mark m where m.examId = ?1", exam.getId()).stream().filter(m -> streamOf.containsKey(m.getStudentId()))
            .collect(Collectors.groupingBy(m -> new Sheet(streamOf.get(m.getStudentId()), m.getSubjectId()), Collectors.counting()));
        var taught = teachers.stream().filter(a -> streams.containsKey(a.getStreamId()) && streams.get(a.getStreamId()).isActive()).map(a -> new Sheet(a.getStreamId(), a.getSubjectId()));
        return new ExamDetailDto(dto(exam), Stream.concat(taught, entered.keySet().stream()).distinct().map(k -> {
            var teacher = SchoolRecords.teacherOf(teachers, k.stream(), k.subject());
            var stream = streams.get(k.stream());
            return new ExamSheetDto(stream.getCode(), grades.get(stream.getGradeId()).getCode(), subjects.get(k.subject()).getCode(), teacher == null ? null : teacher.getTeacherName(),
                entered.getOrDefault(k, 0L).intValue(), students.getOrDefault(k.stream(), 0L).intValue(), mayEnter(teacher));
        }).sorted(Comparator.comparing(ExamSheetDto::streamCode).thenComparing(ExamSheetDto::subjectCode)).toList());
    }

    /** The subject's teacher when they have a sign-in, else whoever enters marks; and always an exam manager. */
    private static boolean mayEnter(TeachingAssignment teacher) {
        var caller = CurrentUser.get();
        return caller.has(MANAGE) || caller.has("edu.marks.enter") && (teacher == null || teacher.getUserName() == null || teacher.isUser(CurrentUser.userName()));
    }

    private void checkMayEnter(Exam exam, ClassStream stream, Subject subject) {
        if (!mayEnter(SchoolRecords.teacherOf(records.teachers(exam.getYear()), stream.getId(), subject.getId()))) {
            throw EduErrors.notYourClass(subject.getCode(), stream.getCode()).toException();
        }
    }

    private Map<UUID, Mark> marks(Exam exam, Subject subject, List<UUID> students) {
        return store.list(Mark.class, "select m from Mark m where m.examId = ?1 and m.subjectId = ?2 and m.studentId in ?3", exam.getId(), subject.getId(), students).stream()
            .collect(Collectors.toMap(Mark::getStudentId, m -> m));
    }

    /** The students of a stream with their marks so far, for those who may enter them. */
    @Transactional(readOnly = true)
    public MarkSheetDto markSheet(String code, String streamCode, String subjectCode) {
        var exam = exam(code);
        var stream = records.stream(streamCode);
        var subject = records.subject(subjectCode);
        checkMayEnter(exam, stream, subject);
        var ids = records.studentsIn(stream, exam.getYear());
        var marks = marks(exam, subject, ids);
        return new MarkSheetDto(exam.getCode(), stream.getCode(), subject.getCode(), exam.getOutOf(), exam.isPublished(),
            records.among(Student.class, ids.stream()).values().stream().filter(s -> s.isActive() || marks.containsKey(s.getId())).sorted(Comparator.comparing(Student::getAdmissionNo))
                .map(s -> new MarkLineDto(s.getAdmissionNo(), s.fullName(), marks.containsKey(s.getId()) ? marks.get(s.getId()).getScore() : null)).toList());
    }

    /** One subject in one stream; a mark without a score is removed. */
    public MarksSavedDto enterMarks(String code, EnterMarksRequest r) {
        var exam = lockedExam(code);
        exam.checkOpen();
        var subject = records.subject(r.subjectCode());
        found(subject.isActive() ? subject : null, "Subject", r.subjectCode());
        var stream = records.stream(r.streamCode());
        checkMayEnter(exam, stream, subject);
        var inputs = orNone(r.marks());
        if (inputs.isEmpty() || inputs.size() > 500 || inputs.stream().anyMatch(m -> m.score() != null && !exam.takes(m.score()))
            || inputs.stream().map(m -> code(m.admissionNo())).distinct().count() != inputs.size()) {
            throw EduErrors.invalid("1-500 marks, one per student, each 0 to " + exam.getOutOf().toPlainString() + " (2 decimals).").toException();
        }
        var enrolled = records.studentsIn(stream, exam.getYear());
        var students = records.among(Student.class, enrolled.stream()).values().stream().collect(Collectors.toMap(Student::getAdmissionNo, s -> s));
        var unknown = inputs.stream().map(m -> code(m.admissionNo())).filter(a -> !students.containsKey(a)).toList();
        if (!unknown.isEmpty()) {
            throw EduErrors.invalid("Not in " + stream.getCode() + " in " + exam.getYear() + ": " + String.join(", ", unknown) + ".").toException();
        }
        var existing = marks(exam, subject, enrolled);
        var saved = 0;
        var removed = 0;
        for (var input : inputs) {
            var student = students.get(code(input.admissionNo())).getId();
            var mark = existing.get(student);
            if (input.score() != null) {
                saved++;
                if (mark == null) {
                    store.add(new Mark(exam.getId(), student, subject.getId(), input.score()));
                } else {
                    mark.change(input.score());
                }
            } else if (mark != null) {
                removed++;
                store.remove(mark);
            }
        }
        store.flush();
        return new MarksSavedDto(saved, removed);
    }

    @Transactional(readOnly = true)
    public List<CombinationDto> listCombinations(int year) {
        return store.list(Combination.class, "select c from Combination c where c.year = ?1 order by c.code", year).stream().map(this::dto).toList();
    }

    public CombinationDto createCombination(CreateCombinationRequest r) {
        var term = clean(r.termCode()) == null ? null : records.term(r.termCode());
        records.scale(r.scaleCode());
        var parts = orNone(r.parts()).stream().map(p -> new Combination.Part(found(records.find(Exam.class, p.examCode()), "Exam", code(p.examCode())), p.weight())).toList();
        var combination = new Combination(r.code(), r.name(), r.year(), term, r.scaleCode(), parts);
        var exists = EduErrors.exists("Combination", combination.getCode());
        if (records.find(Exam.class, combination.getCode()) != null) {
            throw exists.toException();
        }
        store.add(combination);
        store.flushOr(exists);
        return dto(combination);
    }

    private CombinationDto dto(Combination c) {
        return new CombinationDto(c.getCode(), c.getName(), c.getYear(), c.getTermId() == null ? null : store.find(Term.class, c.getTermId()).getCode(), c.getScaleCode(),
            c.getParts().stream().map(p -> new CombinationPartInput(store.find(Exam.class, p.getExamId()).getCode(), p.getWeight())).toList());
    }

    /** Only the way results are put together; the exams and their marks stay. */
    public void removeCombination(String code) {
        store.remove(found(records.find(Combination.class, code), "Combination", code));
        store.flush();
    }
}
