package com.zen36.education.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Students: admitting, correcting, moving to a stream, leaving, and everybody up a grade at the end of the year. */
@Service
@Transactional
public class StudentService {

    private final Store store;
    private final SchoolRecords records;
    private final Live<EducationOptions> options;

    StudentService(Store store, SchoolRecords records, Live<EducationOptions> options) {
        this.store = store;
        this.records = records;
        this.options = options;
    }

    /** Enrolled in a year; stream null: every stream the user sees. */
    @Transactional(readOnly = true)
    public List<StudentDto> list(int year, String stream) {
        var streams = records.streams();
        var grades = records.all(Grade.class);
        var enrolments = records.enrolments(year).stream().filter(e -> streams.containsKey(e.getStreamId()) && (stream == null || streams.get(e.getStreamId()).getCode().equals(code(stream))))
            .collect(Collectors.toMap(Enrolment::getStudentId, e -> e));
        return records.among(Student.class, enrolments.keySet().stream()).values().stream().sorted(Comparator.comparing(Student::getAdmissionNo))
            .map(s -> dto(s, enrolments.get(s.getId()), streams, grades)).toList();
    }

    @Transactional(readOnly = true)
    public StudentDto get(String admissionNo) { return dto(records.student(admissionNo)); }

    /** The customer in receivables is opened when fees are billed for the first time. */
    public StudentDto admit(AdmitStudentRequest r) {
        var stream = records.openStream(r.streamCode());
        var student = new Student(r.admissionNo(), options.get().customerPrefix(), r.admittedOn(),
            new Student.Details(r.firstName(), r.lastName(), r.otherNames(), r.gender(), r.dateOfBirth(), r.guardianName(), r.guardianPhone(), r.guardianEmail()));
        if (Math.abs(r.year() - r.admittedOn().getYear()) > 1) {
            throw EduErrors.invalid("The enrolment year must be the admission year (or next to it).").toException();
        }
        if (store.first(Student.class, "select s from Student s where s.admissionNo = ?1", student.getAdmissionNo()) != null) {
            throw EduErrors.exists("Student", student.getAdmissionNo()).toException();
        }
        store.add(student);
        store.flushOr(EduErrors.exists("Student", student.getAdmissionNo()));
        store.add(new Enrolment(student.getId(), r.year(), stream.getId()));
        store.flush();
        return dto(student);
    }

    public StudentDto update(String admissionNo, UpdateStudentRequest r) {
        var student = records.lockedStudent(admissionNo);
        student.change(new Student.Details(r.firstName(), r.lastName(), r.otherNames(), r.gender(), r.dateOfBirth(), r.guardianName(), r.guardianPhone(), r.guardianEmail()));
        store.flush();
        return dto(student);
    }

    /** Puts the student in a stream for a year: a change of stream, or enrolled late. */
    public StudentDto move(String admissionNo, MoveStudentRequest r) {
        var student = records.lockedActiveStudent(admissionNo);
        var stream = records.openStream(r.streamCode());
        var current = records.enrolment(student, r.year());
        if (current == null) {
            store.add(new Enrolment(student.getId(), r.year(), stream.getId()));
        } else {
            current.moveTo(stream.getId());
        }
        store.flush();
        return dto(student);
    }

    public StudentDto leave(String admissionNo, LeaveStudentRequest r) {
        var student = records.lockedStudent(admissionNo);
        student.leave(r.status(), r.on());
        store.flush();
        return dto(student);
    }

    /**
     * End of the year: every active student goes up a grade, to the stream of the same name; the highest grade graduates. Those enrolled for next year already are left alone, so it
     * may run again.
     */
    public PromotionDto promote(PromoteRequest r) {
        var to = r.fromYear() + 1;
        var grades = records.all(Grade.class);
        var streams = records.all(ClassStream.class);
        var top = grades.values().stream().filter(Grade::isActive).mapToInt(Grade::getLevel).max().orElse(-1);
        var already = records.enrolments(to).stream().map(Enrolment::getStudentId).collect(Collectors.toSet());
        var streamOf = records.enrolments(r.fromYear()).stream().filter(e -> !already.contains(e.getStudentId())).collect(Collectors.toMap(Enrolment::getStudentId, Enrolment::getStreamId));
        var today = SchoolRecords.today();
        var promoted = 0;
        var graduated = 0;
        var unplaced = new ArrayList<String>();
        var students = records.among(Student.class, streamOf.keySet().stream()).values().stream().filter(Student::isActive).sorted(Comparator.comparing(Student::getAdmissionNo)).toList();
        for (var student : students) {
            var stream = streams.get(streamOf.get(student.getId()));
            var level = grades.get(stream.getGradeId()).getLevel();
            if (level == top) {
                student.leave(StudentStatus.Graduated, today.isBefore(student.getAdmittedOn()) ? student.getAdmittedOn() : today);
                graduated++;
                continue;
            }
            var next = streams.values().stream().filter(s -> s.isActive() && s.getName().equals(stream.getName()) && grades.get(s.getGradeId()).isActive()
                && grades.get(s.getGradeId()).getLevel() == level + 1).findFirst();
            if (next.isPresent()) {
                store.add(new Enrolment(student.getId(), to, next.get().getId()));
                promoted++;
            } else {
                unplaced.add(student.getAdmissionNo());
            }
        }
        store.flush();
        return new PromotionDto(to, promoted, graduated, unplaced);
    }

    private StudentDto dto(Student s) { return dto(s, records.latestEnrolment(s), records.all(ClassStream.class), records.all(Grade.class)); }

    private static StudentDto dto(Student s, Enrolment e, Map<UUID, ClassStream> streams, Map<UUID, Grade> grades) {
        var stream = e == null ? null : streams.get(e.getStreamId());
        return new StudentDto(s.getId(), s.getAdmissionNo(), s.fullName(), s.getFirstName(), s.getLastName(), s.getOtherNames(), s.getGender(), s.getDateOfBirth(), s.getGuardianName(),
            s.getGuardianPhone(), s.getGuardianEmail(), s.getAdmittedOn(), s.getStatus(), s.getLeftOn(), s.getCustomerCode(), e == null ? null : e.getYear(),
            stream == null ? null : grades.get(stream.getGradeId()).getCode(), stream == null ? null : stream.getCode());
    }
}
