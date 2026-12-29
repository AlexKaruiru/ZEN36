package com.zen36.education.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.domain.*;
import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.BusinessTime;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Component;

/** What every school service looks up. Streams and dormitories of a campus that is not the user's are not found. */
@Component
class SchoolRecords {

    private final Store store;

    SchoolRecords(Store store) { this.store = store; }

    static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    static LocalDate today() { return BusinessTime.today(); }

    static BigDecimal sum(Stream<BigDecimal> amounts) { return amounts.reduce(BigDecimal.ZERO, BigDecimal::add); }

    static <T> List<T> orNone(List<T> list) { return list == null ? List.of() : list; }

    static <T> T found(T record, String what, String key) {
        if (record == null) {
            throw EduErrors.notFound(what, key).toException();
        }
        return record;
    }

    /** Null when missing. */
    <T> T find(Class<T> type, String code) { return store.byCode(type, code(code)); }

    Term term(String code) { return found(find(Term.class, code), "Term", code); }

    Grade grade(String code) { return found(find(Grade.class, code), "Grade", code); }

    Subject subject(String code) { return found(find(Subject.class, code), "Subject", code); }

    GradingScale scale(String code) { return found(find(GradingScale.class, code), "Grading scale", code); }

    static boolean seen(ClassStream stream) { return stream == null || CurrentUser.get().seesUnit(stream.getCampus()); }

    /** Of any campus. */
    ClassStream anyStream(String code) { return found(find(ClassStream.class, code), "Stream", code); }

    ClassStream stream(String code) {
        var stream = find(ClassStream.class, code);
        return found(seen(stream) ? stream : null, "Stream", code);
    }

    /** One that takes students. */
    ClassStream openStream(String code) {
        var stream = stream(code);
        return found(stream.isActive() ? stream : null, "Stream", code);
    }

    Student student(String admissionNo) { return found(store.first(Student.class, "select s from Student s where s.admissionNo = ?1", code(admissionNo)), "Student", admissionNo); }

    /** For a change: two at once wait for each other. */
    Student lockedStudent(String admissionNo) { return store.lock(Student.class, student(admissionNo).getId()); }

    Student lockedActiveStudent(String admissionNo) {
        var student = lockedStudent(admissionNo);
        if (!student.isActive()) {
            throw EduErrors.studentInactive(student.getAdmissionNo()).toException();
        }
        return student;
    }

    /** By id. */
    <T extends AuditableEntity> Map<UUID, T> all(Class<T> type) { return byId(store.list(type, "select x from " + type.getSimpleName() + " x order by x.id")); }

    <T extends AuditableEntity> Map<UUID, T> among(Class<T> type, Stream<UUID> ids) {
        return byId(store.list(type, "select x from " + type.getSimpleName() + " x where x.id in ?1", ids.distinct().toList()));
    }

    private static <T extends AuditableEntity> Map<UUID, T> byId(List<T> rows) { return rows.stream().collect(Collectors.toMap(AuditableEntity::getId, x -> x, (a, b) -> a, LinkedHashMap::new)); }

    /** Of the campuses the user sees. */
    Map<UUID, ClassStream> streams() { return byId(all(ClassStream.class).values().stream().filter(SchoolRecords::seen).toList()); }

    List<Enrolment> enrolments(int year) { return store.list(Enrolment.class, "select e from Enrolment e where e.year = ?1 order by e.id", year); }

    /** The students of a stream in a year. */
    List<UUID> studentsIn(ClassStream stream, int year) {
        return store.list(Enrolment.class, "select e from Enrolment e where e.year = ?1 and e.streamId = ?2", year, stream.getId()).stream().map(Enrolment::getStudentId).toList();
    }

    /** Null without one. */
    Enrolment enrolment(Student s, int year) { return store.first(Enrolment.class, "select e from Enrolment e where e.studentId = ?1 and e.year = ?2", s.getId(), year); }

    /** Null without one. */
    ClassStream streamOf(Student s, int year) {
        var enrolment = enrolment(s, year);
        return enrolment == null ? null : store.find(ClassStream.class, enrolment.getStreamId());
    }

    /** The latest; null without one. */
    Enrolment latestEnrolment(Student s) { return store.first(Enrolment.class, "select e from Enrolment e where e.studentId = ?1 order by e.year desc", s.getId()); }

    /** Seen through the stream they were in last. */
    Student visibleStudent(String admissionNo) {
        var student = student(admissionNo);
        var latest = latestEnrolment(student);
        return found(latest == null || seen(store.find(ClassStream.class, latest.getStreamId())) ? student : null, "Student", admissionNo);
    }

    /** Everybody who teaches in a year. */
    List<TeachingAssignment> teachers(int year) { return store.list(TeachingAssignment.class, "select a from TeachingAssignment a where a.year = ?1 order by a.id", year); }

    /** Null when nobody does. subject null: the class teacher. */
    static TeachingAssignment teacherOf(List<TeachingAssignment> teachers, UUID stream, UUID subject) {
        return teachers.stream().filter(a -> a.teaches(stream, subject)).findFirst().orElse(null);
    }

    /** Null without a structure. */
    FeeStructure feesOf(Term term, UUID gradeId) { return store.first(FeeStructure.class, "select f from FeeStructure f where f.termId = ?1 and f.gradeId = ?2", term.getId(), gradeId); }

    List<FeeBilling> billings(Term term, Student s) {
        return store.list(FeeBilling.class, "select b from FeeBilling b where b.termId = ?1 and b.studentId = ?2 order by b.sequence", term.getId(), s.getId());
    }

    List<FeeOptIn> optIns(Term term, Student s) { return store.list(FeeOptIn.class, "select o from FeeOptIn o where o.termId = ?1 and o.studentId = ?2 order by o.item", term.getId(), s.getId()); }

    List<Bursary> bursaries(Term term, Student s) { return store.list(Bursary.class, "select b from Bursary b where b.termId = ?1 and b.studentId = ?2 order by b.id", term.getId(), s.getId()); }

    /** Null for a day scholar. */
    BoardingAllocation bedOf(Student s, Term term) {
        return store.first(BoardingAllocation.class, "select a from BoardingAllocation a where a.studentId = ?1 and a.termId = ?2", s.getId(), term.getId());
    }
}
