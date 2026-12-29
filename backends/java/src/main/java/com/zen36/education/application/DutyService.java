package com.zen36.education.application;

import static com.zen36.education.application.SchoolRecords.found;
import static com.zen36.education.application.SchoolRecords.orNone;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.education.application.SchoolDtos.*;
import com.zen36.education.domain.*;
import com.zen36.infrastructure.persistence.Store;
import java.time.LocalDate;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.TreeMap;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Rosters of the teachers on duty. */
@Service
@Transactional
public class DutyService {

    private final Store store;
    private final SchoolRecords records;

    DutyService(Store store, SchoolRecords records) {
        this.store = store;
        this.records = records;
    }

    private DutyRoster roster(String code) { return found(records.find(DutyRoster.class, code), "Roster", code); }

    private DutyRoster lockedRoster(String code) { return store.lock(DutyRoster.class, roster(code).getId()); }

    private List<DutyAssignment> duties(DutyRoster r) { return store.list(DutyAssignment.class, "select a from DutyAssignment a where a.rosterId = ?1 order by a.fromDate, a.staffNo", r.getId()); }

    @Transactional(readOnly = true)
    public List<DutyRosterSummaryDto> rosters() {
        var terms = records.all(Term.class);
        return store.list(DutyRoster.class, "select r from DutyRoster r order by r.startDate desc, r.code").stream().map(r -> new DutyRosterSummaryDto(r.getCode(), r.getName(),
            terms.get(r.getTermId()).getCode(), r.getStartDate(), r.getEndDate(), r.getTeachersPerSlot(), r.getSlotLength())).toList();
    }

    /** Without teachers: everybody who teaches that year. */
    public DutyRosterDto createRoster(CreateDutyRosterRequest r) {
        var term = records.term(r.termCode());
        var roster = new DutyRoster(r.code(), r.name(), term, r.startDate(), r.endDate(), r.teachersPerSlot(), r.slotLength());
        store.add(roster);
        store.flushOr(EduErrors.exists("Roster", roster.getCode()));
        plan(roster, term, roster.getStartDate(), r.teachers(), r.away(), List.of());
        return dto(roster, term);
    }

    @Transactional(readOnly = true)
    public DutyRosterDto getRoster(String code) {
        var roster = roster(code);
        return dto(roster, store.find(Term.class, roster.getTermId()));
    }

    /** Plans again from a day on. What came before stays and counts for fair turns; without teachers it takes those on the roster. */
    public DutyRosterDto regenerate(String code, RegenerateRosterRequest r) {
        var roster = lockedRoster(code);
        var term = store.find(Term.class, roster.getTermId());
        var all = duties(roster);
        var kept = all.stream().filter(a -> a.getFromDate().isBefore(r.fromDate())).toList();
        all.stream().filter(a -> !kept.contains(a)).forEach(store::remove);
        store.flush();
        var teachers = r.teachers() != null ? r.teachers()
            : all.stream().collect(Collectors.toMap(DutyAssignment::getStaffNo, DutyAssignment::getTeacherName, (a, b) -> a, LinkedHashMap::new)).entrySet().stream()
                .map(e -> new DutyTeacherInput(e.getKey(), e.getValue())).toList();
        plan(roster, term, r.fromDate(), teachers, r.away(), kept);
        return dto(roster, term);
    }

    private void plan(DutyRoster roster, Term term, LocalDate from, List<DutyTeacherInput> wanted, List<AwayInput> away, List<DutyAssignment> kept) {
        var pool = wanted != null && !wanted.isEmpty() ? wanted.stream().map(t -> new DutyPlanner.Teacher(code(t.staffNo()), t.name() == null ? "" : t.name().strip())).toList()
            : records.teachers(term.getYear()).stream().collect(Collectors.toMap(TeachingAssignment::getStaffNo, TeachingAssignment::getTeacherName, (a, b) -> a, TreeMap::new)).entrySet().stream()
                .map(e -> new DutyPlanner.Teacher(e.getKey(), e.getValue())).toList();
        if (pool.size() < roster.getTeachersPerSlot() || pool.stream().anyMatch(DutyPlanner.Teacher::unfit) || pool.stream().map(DutyPlanner.Teacher::staffNo).distinct().count() != pool.size()) {
            throw EduErrors.invalid("Need at least " + roster.getTeachersPerSlot() + " different teachers (staff number and name) for the roster.").toException();
        }
        DutyPlanner.plan(roster.slots(from), pool, roster.getTeachersPerSlot(), orNone(away).stream().map(a -> new DutyPlanner.Away(code(a.staffNo()), a.from(), a.to())).toList(),
                kept.stream().collect(Collectors.groupingBy(DutyAssignment::getStaffNo, Collectors.counting())))
            .forEach((slot, teachers) -> teachers.forEach(t -> store.add(new DutyAssignment(roster.getId(), slot, t))));
        store.flush();
    }

    /** Hands one teacher's duty on a day to another. */
    public DutyRosterDto swap(String code, SwapDutyRequest r) {
        var roster = lockedRoster(code);
        var slot = duties(roster).stream().filter(a -> !a.getFromDate().isAfter(r.date()) && !a.getToDate().isBefore(r.date())).toList();
        var from = code(r.fromStaffNo());
        var to = new DutyPlanner.Teacher(code(r.toStaffNo()), r.toName().strip());
        var duty = found(slot.stream().filter(a -> a.getStaffNo().equals(from)).findFirst().orElse(null), "Duty", from + " on " + r.date());
        if (to.unfit() || slot.stream().anyMatch(a -> a.getStaffNo().equals(to.staffNo()))) {
            throw EduErrors.invalid(to.staffNo() + " is already on duty in that slot, or the staff number/name is not valid.").toException();
        }
        duty.handOver(to);
        store.flush();
        return dto(roster, store.find(Term.class, roster.getTermId()));
    }

    @Transactional(readOnly = true)
    public List<OnDutyDto> onDuty(LocalDate date) {
        var rosters = records.all(DutyRoster.class);
        return store.list(DutyAssignment.class, "select a from DutyAssignment a where a.fromDate <= ?1 and a.toDate >= ?1 order by a.staffNo", date).stream()
            .map(a -> new OnDutyDto(rosters.get(a.getRosterId()).getCode(), rosters.get(a.getRosterId()).getName(), a.getFromDate(), a.getToDate(), a.getStaffNo(), a.getTeacherName()))
            .sorted(Comparator.comparing(OnDutyDto::rosterCode)).toList();
    }

    /** One that has not started; one that has is the record of who was on duty. */
    public void removeRoster(String code) {
        var roster = lockedRoster(code);
        if (!roster.getStartDate().isAfter(SchoolRecords.today())) {
            throw EduErrors.inUse("Roster " + roster.getCode() + " has started").toException();
        }
        duties(roster).forEach(store::remove);
        store.flush();
        store.remove(roster);
        store.flush();
    }

    private DutyRosterDto dto(DutyRoster r, Term term) {
        var slots = duties(r).stream().collect(Collectors.groupingBy(a -> new DutyRoster.Slot(a.getFromDate(), a.getToDate()), LinkedHashMap::new, Collectors.toList())).entrySet().stream()
            .map(e -> new DutySlotDto(e.getKey().from(), e.getKey().to(), e.getValue().stream().map(a -> new DutyTeacherInput(a.getStaffNo(), a.getTeacherName())).toList())).toList();
        return new DutyRosterDto(r.getCode(), r.getName(), term.getCode(), r.getStartDate(), r.getEndDate(), r.getTeachersPerSlot(), r.getSlotLength(), slots,
            slots.stream().filter(s -> s.teachers().size() < r.getTeachersPerSlot()).map(DutySlotDto::from).toList());
    }
}
