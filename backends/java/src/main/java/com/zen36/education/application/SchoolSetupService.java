package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.orNone;
import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.identity.contracts.Organisation;
import com.zen36.identity.contracts.UserDirectory;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.ChartOfAccounts;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Terms, grades and streams, subjects, who teaches what, grading scales, and the lists the forms choose from. */
@Service
@Transactional
public class SchoolSetupService {

    private static final String SET_UP = "edu.setup.manage";

    private final Store store;
    private final SchoolRecords records;
    private final UserDirectory users;
    private final Organisation organisation;
    private final ChartOfAccounts accounts;
    private final Live<EducationOptions> options;

    SchoolSetupService(Store store, SchoolRecords records, UserDirectory users, Organisation organisation, ChartOfAccounts accounts, Live<EducationOptions> options) {
        this.store = store;
        this.records = records;
        this.users = users;
        this.organisation = organisation;
        this.accounts = accounts;
        this.options = options;
    }

    /** Empty lists for what the user may not set up. */
    @Transactional(readOnly = true)
    public SchoolChoicesDto choices() {
        var set = options.get();
        var caller = CurrentUser.get();
        var setsUp = caller.has(SET_UP);
        return new SchoolChoicesDto(set.feesReady(), set.currencyCode(),
            setsUp ? users.activeUsers().stream().map(u -> new SchoolChoiceDto(u.userName(), u.displayName())).toList() : List.of(),
            setsUp || caller.has("edu.boarding.manage")
                ? organisation.listUnits().stream().filter(u -> u.isActive() && !u.kind().equals("Department") && caller.seesUnit(u.code()))
                    .sorted(Comparator.comparing(Organisation.OrgUnitInfo::name)).map(u -> new SchoolChoiceDto(u.code(), u.name())).toList() : List.of(),
            caller.has("edu.fees.manage")
                ? accounts.activeAccounts().stream().filter(a -> a.type().equals("Income")).map(a -> new SchoolAccountDto(a.code(), a.name(), a.type())).toList() : List.of());
    }

    @Transactional(readOnly = true)
    public List<TermDto> listTerms() { return store.list(Term.class, "select t from Term t order by t.startDate").stream().map(SchoolSetupService::dto).toList(); }

    public TermDto createTerm(CreateTermRequest r) {
        var term = new Term(r.code(), r.year(), r.number(), r.name(), r.startDate(), r.endDate());
        store.add(term);
        store.flushOr(EduErrors.exists("Term", term.getCode()));
        return dto(term);
    }

    /** Name and dates; the exams of the term must stay inside them. */
    public TermDto changeTerm(String code, ChangeTermRequest r) {
        var term = records.term(code);
        var outside = store.first(Exam.class, "select e from Exam e where e.termId = ?1 and (e.satOn < ?2 or e.satOn > ?3) order by e.satOn", term.getId(), r.startDate(), r.endDate());
        if (outside != null) {
            throw EduErrors.invalid("Exam " + outside.getCode() + " was sat on " + outside.getSatOn() + ", outside these dates.").toException();
        }
        term.change(r.name(), r.startDate(), r.endDate());
        store.flush();
        return dto(term);
    }

    private static TermDto dto(Term t) { return new TermDto(t.getId(), t.getCode(), t.getYear(), t.getNumber(), t.getName(), t.getStartDate(), t.getEndDate()); }

    @Transactional(readOnly = true)
    public List<GradeDto> listGrades() {
        var streams = records.all(ClassStream.class).values();
        return store.list(Grade.class, "select g from Grade g order by g.level, g.id").stream().map(g -> dto(g, streams)).toList();
    }

    public GradeDto createGrade(CreateGradeRequest r) {
        var grade = new Grade(r.code(), r.name(), r.level());
        store.add(grade);
        store.flushOr(EduErrors.exists("Grade", grade.getCode()));
        return dto(grade, List.of());
    }

    public GradeDto changeGrade(String code, ChangeGradeRequest r) {
        var grade = records.grade(code);
        grade.change(r.name(), r.level(), r.isActive());
        store.flush();
        return dto(grade, records.all(ClassStream.class).values());
    }

    private static GradeDto dto(Grade g, Collection<ClassStream> streams) {
        return new GradeDto(g.getId(), g.getCode(), g.getName(), g.getLevel(), g.isActive(),
            streams.stream().filter(s -> s.getGradeId().equals(g.getId())).sorted(Comparator.comparing(ClassStream::getName)).map(s -> dto(s, g)).toList());
    }

    public StreamDto createStream(CreateStreamRequest r) {
        var grade = records.grade(r.gradeCode());
        var stream = new ClassStream(r.code(), grade.getId(), r.name(), r.campus());
        store.add(stream);
        store.flushOr(EduErrors.exists("Stream", stream.getCode()));
        return dto(stream, grade);
    }

    public StreamDto changeStream(String code, ChangeStreamRequest r) {
        var stream = records.stream(code);
        stream.change(r.name(), r.campus(), r.isActive());
        store.flushOr(EduErrors.exists("Stream", stream.getName()));
        return dto(stream, store.find(Grade.class, stream.getGradeId()));
    }

    private static StreamDto dto(ClassStream s, Grade g) { return new StreamDto(s.getId(), s.getCode(), g.getCode(), s.getName(), s.getCampus(), s.isActive()); }

    @Transactional(readOnly = true)
    public List<SubjectDto> listSubjects() { return store.list(Subject.class, "select s from Subject s order by s.code").stream().map(SchoolSetupService::dto).toList(); }

    public SubjectDto createSubject(CreateSubjectRequest r) {
        var subject = new Subject(r.code(), r.name(), r.department());
        store.add(subject);
        store.flushOr(EduErrors.exists("Subject", subject.getCode()));
        return dto(subject);
    }

    public SubjectDto changeSubject(String code, ChangeSubjectRequest r) {
        var subject = records.subject(code);
        subject.change(r.name(), r.department(), r.isActive());
        store.flush();
        return dto(subject);
    }

    private static SubjectDto dto(Subject s) { return new SubjectDto(s.getId(), s.getCode(), s.getName(), s.isActive(), s.getDepartment()); }

    @Transactional(readOnly = true)
    public List<AssignmentDto> listAssignments(int year) {
        var streams = records.all(ClassStream.class);
        var subjects = records.all(Subject.class);
        return records.teachers(year).stream().map(a -> dto(a, streams.get(a.getStreamId()), a.getSubjectId() == null ? null : subjects.get(a.getSubjectId())))
            .sorted(Comparator.comparing(AssignmentDto::streamCode).thenComparing(AssignmentDto::subjectCode, Comparator.nullsFirst(Comparator.naturalOrder()))).toList();
    }

    /** Sets or replaces who teaches a subject in a stream for a year; without a subject: the class teacher. */
    public AssignmentDto assignTeacher(AssignTeacherRequest r) {
        var stream = records.anyStream(r.streamCode());
        var subject = clean(r.subjectCode()) == null ? null : records.subject(r.subjectCode());
        if (r.year() < 2000 || r.year() > 2200) {
            throw EduErrors.invalid("Year 2000-2200.").toException();
        }
        var subjectId = subject == null ? null : subject.getId();
        var teacher = SchoolRecords.teacherOf(records.teachers(r.year()), stream.getId(), subjectId);
        var isNew = teacher == null;
        if (isNew) {
            teacher = new TeachingAssignment(r.year(), stream.getId(), subjectId);
        }
        teacher.assign(r.staffNo(), r.teacherName(), r.userName());
        if (isNew) {
            store.add(teacher);
        }
        store.flushOr(EduErrors.exists("Assignment", r.year() + " " + stream.getCode() + " " + (subject == null ? "class teacher" : subject.getCode())));
        return dto(teacher, stream, subject);
    }

    private static AssignmentDto dto(TeachingAssignment a, ClassStream stream, Subject subject) {
        return new AssignmentDto(a.getYear(), stream.getCode(), subject == null ? null : subject.getCode(), a.getStaffNo(), a.getTeacherName(), a.getUserName());
    }

    @Transactional(readOnly = true)
    public List<ScaleDto> listScales() { return store.list(GradingScale.class, "select s from GradingScale s order by s.code").stream().map(SchoolSetupService::dto).toList(); }

    public ScaleDto createScale(CreateScaleRequest r) {
        var scale = new GradingScale(r.code(), r.name(), orNone(r.bands()).stream().map(b -> new GradingScale.Band(b.min(), b.grade(), b.points(), b.remark())).toList());
        store.add(scale);
        store.flushOr(EduErrors.exists("Grading scale", scale.getCode()));
        return dto(scale);
    }

    private static ScaleDto dto(GradingScale s) {
        return new ScaleDto(s.getCode(), s.getName(), s.getBands().stream().map(b -> new GradeBandInput(b.getMin(), b.getGrade(), b.getPoints(), b.getRemark())).toList());
    }
}
