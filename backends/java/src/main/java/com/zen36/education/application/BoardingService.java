package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.found;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.Error.DomainException;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Dormitories, who sleeps where in a term, and boarders out on exeat. */
@Service
@Transactional
public class BoardingService {

    private final Store store;
    private final SchoolRecords records;

    BoardingService(Store store, SchoolRecords records) {
        this.store = store;
        this.records = records;
    }

    /** Of the campuses the user sees. */
    private List<Dormitory> dormitories() {
        var caller = CurrentUser.get();
        return store.list(Dormitory.class, "select d from Dormitory d order by d.code").stream().filter(d -> caller.seesUnit(d.getCampus())).toList();
    }

    private List<BoardingAllocation> beds(Term term) { return store.list(BoardingAllocation.class, "select a from BoardingAllocation a where a.termId = ?1", term.getId()); }

    @Transactional(readOnly = true)
    public List<DormitoryDto> listDormitories() { return dormitories().stream().map(BoardingService::dto).toList(); }

    public DormitoryDto createDormitory(CreateDormitoryRequest r) {
        var dormitory = new Dormitory(r.code(), r.name(), r.gender(), r.capacity(), r.campus());
        store.add(dormitory);
        store.flushOr(EduErrors.exists("Dormitory", dormitory.getCode()));
        return dto(dormitory);
    }

    public DormitoryDto changeDormitory(String code, ChangeDormitoryRequest r) {
        var dormitory = found(records.find(Dormitory.class, code), "Dormitory", code);
        dormitory.change(r.capacity(), r.isActive());
        store.flush();
        return dto(dormitory);
    }

    private static DormitoryDto dto(Dormitory d) { return new DormitoryDto(d.getId(), d.getCode(), d.getName(), d.getGender(), d.getCapacity(), d.getCampus(), d.isActive()); }

    /** Gives the student a bed for the term, or another one. */
    public BoarderDto allocate(AllocateBedRequest r) {
        var student = records.lockedActiveStudent(r.admissionNo());
        var term = records.term(r.termCode());
        var wanted = records.find(Dormitory.class, r.dormitoryCode());
        found(wanted != null && wanted.isActive() && CurrentUser.get().seesUnit(wanted.getCampus()) ? wanted : null, "Dormitory", r.dormitoryCode());
        var dormitory = store.lock(Dormitory.class, wanted.getId()); // two for the last bed wait for each other
        var current = records.bedOf(student, term);
        dormitory.checkRoomFor(student, r.bedNo(), taken(dormitory, beds(term).stream().filter(a -> a != current)));
        if (current != null) {
            store.remove(current);
            store.flush();
        }
        var bed = new BoardingAllocation(student.getId(), term.getId(), dormitory.getId(), r.bedNo());
        store.add(bed);
        store.flushOr(EduErrors.exists("Bed", dormitory.getCode() + " " + r.bedNo()));
        return dto(bed, student, dormitory);
    }

    /** The bed numbers of those in the dormitory; null for one without a number. */
    private static List<String> taken(Dormitory d, Stream<BoardingAllocation> beds) {
        return beds.filter(a -> a.getDormitoryId().equals(d.getId())).map(BoardingAllocation::getBedNo).collect(Collectors.toCollection(ArrayList::new));
    }

    /** Takes the bed away for the term. Fees billed already stay: adjust the invoice in receivables. */
    public boolean makeDayScholar(String admissionNo, String termCode) {
        var student = store.first(Student.class, "select s from Student s where s.admissionNo = ?1", code(admissionNo));
        var term = records.find(Term.class, termCode);
        store.remove(found(student == null || term == null ? null : records.bedOf(student, term), "Boarding allocation", admissionNo + " " + termCode));
        store.flush();
        return true;
    }

    /** Last term's beds for the new term, for active students without one yet; may run again. */
    public RollOverDto rollOver(RollOverRequest r) {
        var from = records.term(r.fromTermCode());
        var to = records.term(r.toTermCode());
        var dormitories = store.lockAll(Dormitory.class, List.copyOf(records.all(Dormitory.class).keySet())).stream().collect(Collectors.toMap(Dormitory::getId, d -> d));
        var source = beds(from);
        var students = records.among(Student.class, source.stream().map(BoardingAllocation::getStudentId));
        var there = new ArrayList<>(beds(to));
        var already = there.stream().map(BoardingAllocation::getStudentId).collect(Collectors.toSet());
        var copied = 0;
        var skipped = 0;
        var notCopied = new ArrayList<String>();
        for (var bed : source.stream().sorted(Comparator.comparing(a -> students.get(a.getStudentId()).getAdmissionNo())).toList()) {
            var student = students.get(bed.getStudentId());
            var dormitory = dormitories.get(bed.getDormitoryId());
            if (already.contains(student.getId())) {
                skipped++;
            } else if (student.isActive() && dormitory.isActive() && fits(student, bed, dormitory, there)) {
                var copy = new BoardingAllocation(student.getId(), to.getId(), dormitory.getId(), bed.getBedNo());
                store.add(copy);
                there.add(copy);
                copied++;
            } else {
                notCopied.add(student.getAdmissionNo());
            }
        }
        store.flush();
        return new RollOverDto(copied, skipped, notCopied);
    }

    private static boolean fits(Student student, BoardingAllocation bed, Dormitory dormitory, List<BoardingAllocation> there) {
        try {
            dormitory.checkRoomFor(student, bed.getBedNo(), taken(dormitory, there.stream()));
            return true;
        } catch (DomainException refused) {
            return false;
        }
    }

    /** dormitoryCode null: all. */
    @Transactional(readOnly = true)
    public List<BoarderDto> listBoarders(String termCode, String dormitoryCode) {
        var term = records.term(termCode);
        var dormitories = dormitories().stream().filter(d -> dormitoryCode == null || d.getCode().equals(code(dormitoryCode))).collect(Collectors.toMap(Dormitory::getId, d -> d));
        var beds = beds(term).stream().filter(a -> dormitories.containsKey(a.getDormitoryId())).toList();
        var students = records.among(Student.class, beds.stream().map(BoardingAllocation::getStudentId));
        return beds.stream().map(a -> dto(a, students.get(a.getStudentId()), dormitories.get(a.getDormitoryId()))).sorted(Comparator.comparing(BoarderDto::dormitoryCode)
            .thenComparing(BoarderDto::bedNo, Comparator.nullsFirst(Comparator.naturalOrder())).thenComparing(BoarderDto::admissionNo)).toList();
    }

    private static BoarderDto dto(BoardingAllocation bed, Student s, Dormitory d) { return new BoarderDto(s.getAdmissionNo(), s.fullName(), s.getGender(), d.getCode(), d.getName(), bed.getBedNo()); }

    @Transactional(readOnly = true)
    public List<OccupancyDto> occupancy(String termCode) {
        var used = beds(records.term(termCode)).stream().collect(Collectors.groupingBy(BoardingAllocation::getDormitoryId, Collectors.counting()));
        return dormitories().stream().map(d -> {
            var occupied = used.getOrDefault(d.getId(), 0L).intValue();
            return new OccupancyDto(d.getCode(), d.getName(), d.getGender(), d.getCapacity(), occupied, d.getCapacity() - occupied);
        }).toList();
    }

    /** A boarder leaves now; only once at a time. */
    public ExeatDto sendOut(CreateExeatRequest r) {
        var student = records.lockedStudent(r.admissionNo());
        found(student.isActive() ? student : null, "Student", r.admissionNo());
        var today = SchoolRecords.today();
        if (store.list(Term.class, "select t from Term t where t.startDate <= ?1 and t.endDate >= ?1", today).stream().allMatch(t -> records.bedOf(student, t) == null)) {
            throw EduErrors.invalid(student.getAdmissionNo() + " is not a boarder this term.").toException();
        }
        if (store.first(Exeat.class, "select e from Exeat e where e.studentId = ?1 and e.returnedAt is null", student.getId()) != null) {
            throw EduErrors.invalid(student.getAdmissionNo() + " is already out on exeat.").toException();
        }
        var exeat = new Exeat(student.getId(), SchoolRecords.now(), r.expectedBack(), r.reason(), r.collectedBy());
        store.add(exeat);
        store.flush();
        return dto(exeat, student);
    }

    public ExeatDto cameBack(UUID id) {
        var exeat = found(store.lock(Exeat.class, id), "Exeat", id.toString());
        exeat.cameBack(SchoolRecords.now());
        store.flush();
        return dto(exeat, store.find(Student.class, exeat.getStudentId()));
    }

    @Transactional(readOnly = true)
    public List<ExeatDto> outNow() {
        var out = store.list(Exeat.class, "select e from Exeat e where e.returnedAt is null order by e.expectedBack");
        var students = records.among(Student.class, out.stream().map(Exeat::getStudentId));
        return out.stream().map(e -> dto(e, students.get(e.getStudentId()))).toList();
    }

    private static ExeatDto dto(Exeat e, Student s) {
        return new ExeatDto(e.getId(), s.getAdmissionNo(), s.fullName(), e.getLeftAt(), e.getExpectedBack(), e.getReason(), e.getCollectedBy(), e.getReturnedAt(), e.overdue(SchoolRecords.now()));
    }
}
