package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.orNone;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.Collection;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** The daily class register: taken by the class teacher, or by those who manage students. */
@Service
@Transactional
public class RegisterService {

    private final Store store;
    private final SchoolRecords records;

    RegisterService(Store store, SchoolRecords records) {
        this.store = store;
        this.records = records;
    }

    public RegisterDto take(TakeRegisterRequest r) {
        var stream = records.stream(r.streamCode());
        var year = r.date().getYear();
        if (r.date().isAfter(SchoolRecords.today())) {
            throw EduErrors.invalid("The register cannot be taken for a future date.").toException();
        }
        var caller = CurrentUser.get();
        var classTeacher = SchoolRecords.teacherOf(records.teachers(year), stream.getId(), null);
        if (!caller.has("edu.students.manage") && (classTeacher == null || !classTeacher.isUser(CurrentUser.userName()))) {
            throw EduErrors.notClassTeacher(stream.getCode()).toException();
        }
        var marks = orNone(r.marks());
        if (marks.isEmpty() || marks.size() > 500 || marks.stream().anyMatch(m -> m.status() == null || longer(clean(m.note()), 200))
            || marks.stream().map(m -> code(m.admissionNo())).distinct().count() != marks.size()) {
            throw EduErrors.invalid("Register: 1-500 students once each, a status (Present, Absent, Late, Excused) and notes up to 200 characters.").toException();
        }
        var roll = roll(stream, year).stream().collect(Collectors.toMap(Student::getAdmissionNo, s -> s));
        marks.stream().filter(m -> !roll.containsKey(code(m.admissionNo()))).findFirst().ifPresent(m -> {
            throw EduErrors.invalid(m.admissionNo() + " is not an active student of " + stream.getCode() + " in " + year + ".").toException();
        });
        store.lock(ClassStream.class, stream.getId()); // two at once wait for each other
        var existing = marksOn(r.date(), roll.values());
        for (var m : marks) {
            var student = roll.get(code(m.admissionNo()));
            var mark = existing.get(student.getId());
            var isNew = mark == null;
            if (isNew) {
                mark = new AttendanceMark(r.date(), student.getId());
            }
            mark.set(stream.getId(), m.status(), m.note(), CurrentUser.userName());
            if (isNew) {
                store.add(mark);
            }
        }
        store.flush();
        return register(stream, r.date());
    }

    @Transactional(readOnly = true)
    public RegisterDto register(String streamCode, LocalDate date) { return register(records.stream(streamCode), date); }

    private RegisterDto register(ClassStream stream, LocalDate date) {
        var roll = roll(stream, date.getYear());
        var marks = marksOn(date, roll);
        var lines = roll.stream().map(s -> {
            var mark = marks.get(s.getId());
            return new RegisterLineDto(s.getAdmissionNo(), s.fullName(), mark == null ? null : mark.getStatus(), mark == null ? null : mark.getNote());
        }).toList();
        var count = marks.values().stream().collect(Collectors.groupingBy(AttendanceMark::getStatus, Collectors.counting()));
        return new RegisterDto(stream.getCode(), date, of(count, AttendanceStatus.Present), of(count, AttendanceStatus.Absent), of(count, AttendanceStatus.Late), of(count, AttendanceStatus.Excused),
            roll.size() - marks.size(), lines);
    }

    private static int of(Map<AttendanceStatus, Long> count, AttendanceStatus status) { return count.getOrDefault(status, 0L).intValue(); }

    /** Per student over the days of the term so far: a stream, or one student. */
    @Transactional(readOnly = true)
    public List<AttendanceSummaryDto> summary(String termCode, String streamCode, String admissionNo) {
        var term = records.term(termCode);
        var streams = records.streams();
        var only = clean(streamCode) == null ? null : records.stream(streamCode);
        var student = clean(admissionNo) == null ? null : records.student(admissionNo);
        var streamOf = records.enrolments(term.getYear()).stream().filter(e -> streams.containsKey(e.getStreamId()) && (only == null || e.getStreamId().equals(only.getId()))
            && (student == null || e.getStudentId().equals(student.getId()))).collect(Collectors.toMap(Enrolment::getStudentId, e -> streams.get(e.getStreamId())));
        if (student != null && streamOf.isEmpty()) {
            throw EduErrors.notFound("Student", admissionNo).toException();
        }
        var marks = store.list(AttendanceMark.class, "select a from AttendanceMark a where a.studentId in ?1 and a.date between ?2 and ?3", List.copyOf(streamOf.keySet()), term.getStartDate(),
            term.getEndDate().isBefore(SchoolRecords.today()) ? term.getEndDate() : SchoolRecords.today()).stream().collect(Collectors.groupingBy(AttendanceMark::getStudentId));
        return records.among(Student.class, streamOf.keySet().stream()).values().stream().map(s -> summary(s, streamOf.get(s.getId()), marks.getOrDefault(s.getId(), List.of())))
            .sorted(Comparator.comparing(AttendanceSummaryDto::streamCode).thenComparing(AttendanceSummaryDto::admissionNo)).toList();
    }

    private static AttendanceSummaryDto summary(Student s, ClassStream stream, List<AttendanceMark> marks) {
        var count = marks.stream().collect(Collectors.groupingBy(AttendanceMark::getStatus, Collectors.counting()));
        var present = of(count, AttendanceStatus.Present);
        var late = of(count, AttendanceStatus.Late);
        return new AttendanceSummaryDto(s.getAdmissionNo(), s.fullName(), stream.getCode(), marks.size(), present, late, of(count, AttendanceStatus.Absent), of(count, AttendanceStatus.Excused),
            marks.isEmpty() ? BigDecimal.ZERO : BigDecimal.valueOf(100L * (present + late)).divide(BigDecimal.valueOf(marks.size()), 2, RoundingMode.HALF_UP));
    }

    private List<Student> roll(ClassStream stream, int year) {
        return records.among(Student.class, records.studentsIn(stream, year).stream()).values().stream().filter(Student::isActive).sorted(Comparator.comparing(Student::getAdmissionNo)).toList();
    }

    private Map<UUID, AttendanceMark> marksOn(LocalDate date, Collection<Student> students) {
        return store.list(AttendanceMark.class, "select a from AttendanceMark a where a.date = ?1 and a.studentId in ?2", date, students.stream().map(Student::getId).toList()).stream()
            .collect(Collectors.toMap(AttendanceMark::getStudentId, a -> a));
    }
}
