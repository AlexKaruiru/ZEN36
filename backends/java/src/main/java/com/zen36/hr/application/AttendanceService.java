package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Who was there: per day, per month and for oneself. Worked out from the clock, leave and holidays each time, never stored. */
@Service
@Transactional
public class AttendanceService {

    private static final String NOT_ONESELF = "Somebody else has to correct your own attendance.";
    private static final int MAX_NOTE = 300;

    private final Store store;
    private final WorkWeekService week;
    private final ClockService clocking;
    private final ClockSetupService setup;
    private final LeaveService leave;
    private final Live<HrOptions> options;

    AttendanceService(Store store, WorkWeekService week, ClockService clocking, ClockSetupService setup, LeaveService leave, Live<HrOptions> options) {
        this.store = store;
        this.week = week;
        this.clocking = clocking;
        this.setup = setup;
        this.leave = leave;
        this.options = options;
    }

    // ---- Looking

    /** Everybody's day. */
    @Transactional(readOnly = true)
    public AttendanceRegisterDto day(LocalDate day) {
        checkDay(day);
        var facts = facts(null, day, day);
        var holiday = facts.calendar().holidayOn(day);
        return new AttendanceRegisterDto(day, holiday == null ? null : holiday.getName(), HrSetupService.employees(store).stream().filter(e -> e.isEmployedOn(day))
            .map(e -> new AttendanceRowDto(e.getCode(), e.getName(), e.getDepartment(), facts.of(e, day))).toList());
    }

    /** Everybody's month, given by its first day. */
    @Transactional(readOnly = true)
    public List<AttendanceMonthRowDto> month(LocalDate period) {
        checkMonth(period);
        var facts = facts(null, period, endOf(period));
        return HrSetupService.employees(store).stream().filter(e -> e.isActiveIn(period)).map(e -> monthRow(e, days(period).map(d -> facts.of(e, d)).toList())).toList();
    }

    private static AttendanceMonthRowDto monthRow(Employee e, List<AttendanceDayDto> days) {
        return new AttendanceMonthRowDto(e.getCode(), e.getName(), e.getDepartment(), count(days, DayStatus.Present) + count(days, DayStatus.Late), count(days, DayStatus.Late),
            count(days, DayStatus.Absent), count(days, DayStatus.Excused), sum(days.stream().map(AttendanceDayDto::leaveDays)), sum(days.stream().map(AttendanceDayDto::hours)), days);
    }

    private static int count(List<AttendanceDayDto> days, DayStatus status) { return (int) days.stream().filter(d -> d.status() == status).count(); }

    private static BigDecimal sum(Stream<BigDecimal> values) { return values.reduce(BigDecimal.ZERO, BigDecimal::add); }

    @Transactional(readOnly = true)
    public AttendanceOneDto one(String code, LocalDate day) {
        checkDay(day);
        return one(HrSetupService.employee(store, code), day);
    }

    /** The signed-in person's month, and whether they are in now. */
    @Transactional(readOnly = true)
    public MyAttendanceDto mine(LocalDate period) {
        var me = leave.linked();
        checkMonth(period);
        var facts = facts(me.getId(), period, endOf(period));
        var open = clocking.open(me.getId());
        return new MyAttendanceDto(me.getCode(), me.getName(), open != null, open == null ? null : open.getAt(), clocking.ownMethods(me), days(period).map(d -> facts.of(me, d)).toList());
    }

    // ---- For payroll

    /** Which working days of a month are not paid, as this client has set it. */
    Function<Employee, PayDays> payDays(LocalDate period) {
        var rules = options.get();
        var facts = facts(null, period, endOf(period));
        var unpaid = store.list(LeaveType.class, "select t from LeaveType t where t.isPaid = false").stream().map(LeaveType::getId).collect(Collectors.toSet());
        var working = days(period).filter(d -> facts.calendar().hoursOn(d) != null).toList();
        return e -> {
            var notEmployed = 0;
            var leaveDays = BigDecimal.ZERO;
            var absent = BigDecimal.ZERO;
            var suspended = BigDecimal.ZERO;
            for (var day : working) {
                if (!e.isEmployedOn(day)) {
                    notEmployed += rules.payOnlyDaysEmployed() ? 1 : 0;
                    continue;
                }
                var given = facts.known(e, day).leave().stream().filter(l -> l.isGivenOn(day)).toList();
                var onUnpaidLeave = rules.deductUnpaidLeave() ? portions(given.stream().filter(l -> unpaid.contains(l.getTypeId()))) : BigDecimal.ZERO;
                leaveDays = leaveDays.add(onUnpaidLeave);
                var suspension = facts.suspendedOn(e, day);
                if (suspension != null) {
                    suspended = suspended.add(suspension.unpaidPart().multiply(BigDecimal.ONE.subtract(onUnpaidLeave))); // never absent as well
                    continue;
                }
                if (rules.deductAbsence() && facts.of(e, day).status() == DayStatus.Absent) {
                    absent = absent.add(BigDecimal.ONE.subtract(portions(given.stream())));
                }
            }
            return new PayDays(BigDecimal.valueOf(working.size()), BigDecimal.valueOf(notEmployed), leaveDays, absent, suspended.setScale(2, RoundingMode.HALF_UP));
        };
    }

    /** At most the whole day. */
    private static BigDecimal portions(Stream<LeaveRequest> leave) { return sum(leave.map(LeaveRequest::getPortion)).min(BigDecimal.ONE); }

    // ---- Correcting

    /** What HR says about a day wins over the clock; without a mark the clock counts again. */
    public AttendanceOneDto mark(String code, LocalDate day, MarkDayRequest r) {
        var employee = HrSetupService.employee(store, code);
        if (day.isAfter(options.get().dayOf(now())) || !employee.isEmployedOn(day)) {
            throw HrErrors.invalid("Choose a day up to today on which this person worked here.").toException();
        }
        checkNotMe(employee);
        var note = store.first(AttendanceNote.class, "select n from AttendanceNote n where n.employeeId = ?1 and n.day = ?2", employee.getId(), day);
        if (r.mark() != null) {
            var kept = note == null ? new AttendanceNote(employee.getId(), day) : note;
            kept.set(r.mark(), r.note());
            if (note == null) {
                store.add(kept);
            }
        } else if (note != null) {
            store.remove(note);
        }
        store.flushOr(HrErrors.BUSY);
        return one(employee, day);
    }

    /** A clocking that was missed. */
    public AttendanceOneDto add(String code, AddClockEventRequest r) {
        var employee = HrSetupService.employee(store, code);
        if (unfit(r.note(), MAX_NOTE) || r.at().isAfter(now()) || !employee.isEmployedOn(options.get().dayOf(r.at()))) {
            throw HrErrors.invalid("Give a time that has passed, while this person worked here, and say why it is entered by hand (at most 300 characters).").toException();
        }
        checkNotMe(employee);
        return one(employee, clocking.enter(employee, r.at(), r.direction(), r.note().trim()).getDay());
    }

    /** A wrong clocking no longer counts, but stays in view. */
    public AttendanceOneDto cancel(UUID eventId, String reason) {
        var event = store.find(ClockEvent.class, eventId);
        if (event == null) {
            throw HrErrors.notFound("The clocking").toException();
        }
        var employee = store.find(Employee.class, event.getEmployeeId());
        checkNotMe(employee);
        event.cancel(CurrentUser.userName(), reason);
        store.flush();
        return one(employee, event.getDay());
    }

    private void checkNotMe(Employee employee) {
        if (leave.isMe(employee.getId())) {
            throw HrErrors.invalid(NOT_ONESELF).toException();
        }
    }

    // ---- The facts

    private AttendanceOneDto one(Employee employee, LocalDate day) {
        var facts = facts(employee.getId(), day, day);
        var places = setup.allPlaces().stream().collect(Collectors.toMap(WorkPlace::getId, WorkPlace::getName));
        var devices = store.list(ClockDevice.class, "select d from ClockDevice d").stream().collect(Collectors.toMap(ClockDevice::getId, ClockDevice::getName));
        return new AttendanceOneDto(employee.getCode(), employee.getName(), facts.of(employee, day), facts.known(employee, day).events().stream().map(e -> new ClockEventDto(e.getId(), e.getAt(),
            e.getDirection(), e.getMethod(), places.get(e.getPlaceId()), devices.get(e.getDeviceId()), e.getLatitude(), e.getLongitude(), e.getAccuracyMeters(), e.getDistanceMeters(), e.getNote(),
            e.getCreatedBy(), e.getVoidedAt(), e.getVoidedBy(), e.getVoidReason())).toList());
    }

    /** employeeId null: of everybody. */
    private Facts facts(UUID employeeId, LocalDate from, LocalDate to) {
        var rules = options.get();
        return new Facts(new DayResult.Rules(week.calendar(), firstDayKept(), now(), rules.wallClock(), rules.lateAfterMinutes()),
            of(ClockEvent.class, "e.day between ?1 and ?2", "e.at", employeeId, from, to).stream().collect(Collectors.groupingBy(ClockEvent::getEmployeeId)),
            of(LeaveRequest.class, "e.fromDate <= ?2 and e.toDate >= ?1", "e.number", employeeId, from, to).stream().collect(Collectors.groupingBy(LeaveRequest::getEmployeeId)),
            of(AttendanceNote.class, "e.day between ?1 and ?2", "e.day", employeeId, from, to).stream().collect(Collectors.toMap(n -> n.getEmployeeId() + " " + n.getDay(), Function.identity())),
            of(Suspension.class, "e.cancelledAt is null and e.fromDate <= ?2 and (e.endedOn is null or e.endedOn >= ?1)", "e.number", employeeId, from, to).stream()
                .collect(Collectors.groupingBy(Suspension::getEmployeeId)));
    }

    private <T> List<T> of(Class<T> type, String when, String order, UUID employeeId, LocalDate from, LocalDate to) {
        var jpql = "select e from " + type.getSimpleName() + " e where " + when;
        return employeeId == null ? store.list(type, jpql + " order by " + order, from, to) : store.list(type, jpql + " and e.employeeId = ?3 order by " + order, from, to, employeeId);
    }

    /** With any attendance, of anybody; null when there is none yet. */
    private LocalDate firstDayKept() {
        return Stream.of("select min(e.day) from ClockEvent e where e.voidedAt is null", "select min(n.day) from AttendanceNote n").flatMap(q -> Stream.ofNullable(store.first(LocalDate.class, q)))
            .min(Comparator.naturalOrder()).orElse(null);
    }

    private record Facts(DayResult.Rules rules, Map<UUID, List<ClockEvent>> events, Map<UUID, List<LeaveRequest>> leave, Map<String, AttendanceNote> notes,
                         Map<UUID, List<Suspension>> suspensions) {

        WorkCalendar calendar() { return rules.calendar(); }

        DayResult.Known known(Employee e, LocalDate day) {
            return new DayResult.Known(events.getOrDefault(e.getId(), List.of()), leave.getOrDefault(e.getId(), List.of()), notes.get(e.getId() + " " + day),
                suspendedOn(e, day) != null);
        }

        /** Null: not suspended. */
        Suspension suspendedOn(Employee e, LocalDate day) { return suspensions.getOrDefault(e.getId(), List.of()).stream().filter(s -> s.covers(day)).findFirst().orElse(null); }

        AttendanceDayDto of(Employee e, LocalDate day) {
            var known = known(e, day);
            var d = DayResult.of(e, day, known, rules);
            var methods = known.events().stream().filter(x -> x.getDay().equals(day) && x.getVoidedAt() == null).map(ClockEvent::getMethod).distinct().sorted().toList();
            return new AttendanceDayDto(day, d.status(), d.firstIn(), d.lastOut(), d.hours(), d.leaveDays(), d.missingOut(), methods, known.note() == null ? null : known.note().getMark(),
                known.note() == null ? null : known.note().getNote());
        }
    }

    private static Stream<LocalDate> days(LocalDate period) { return period.datesUntil(period.plusMonths(1)); }

    private static LocalDate endOf(LocalDate period) { return period.plusMonths(1).minusDays(1); }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    private static void checkDay(LocalDate day) {
        if (day.getYear() < 2000 || day.getYear() > 9000) {
            throw HrErrors.invalid("Choose a day.").toException();
        }
    }

    private static void checkMonth(LocalDate period) {
        if (period.getDayOfMonth() != 1 || period.getYear() < 2000 || period.getYear() > 9000) {
            throw HrErrors.invalid("The month is given by its first day.").toException();
        }
    }
}
