package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.time.temporal.ChronoUnit;
import java.util.List;
import java.util.Locale;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Leave: types, asking, approval, cancelling and balances per calendar year. */
// Not yet: approval by the line manager, a leave year other than the calendar year.
@Service
@Transactional
public class LeaveService {

    private static final String VIEW = "hr.leave.view";
    private static final String MANAGE = "hr.leave.manage";
    private static final int MAX_DAYS_LISTED = 400;

    private final Store store;
    private final DocumentNumbers numbers;
    private final WorkWeekService week;
    private final ApprovalPolicy approvals;

    LeaveService(Store store, DocumentNumbers numbers, WorkWeekService week, ApprovalPolicy approvals) {
        this.store = store;
        this.numbers = numbers;
        this.week = week;
        this.approvals = approvals;
    }

    // ---- Types

    @Transactional(readOnly = true)
    public List<LeaveTypeDto> types() { return allTypes().stream().map(LeaveTypeDto::of).toList(); }

    private List<LeaveType> allTypes() { return store.list(LeaveType.class, "select t from LeaveType t order by t.name"); }

    public LeaveTypeDto createType(CreateLeaveTypeRequest r) {
        var type = LeaveType.create(r.code(), r.name(), r.daysPerYear(), r.isPaid(), r.countsAllDays(), r.carryOverDays());
        store.add(type);
        store.flushOr(HrErrors.exists("Leave type " + type.getCode()));
        return LeaveTypeDto.of(type);
    }

    public LeaveTypeDto updateType(String code, UpdateLeaveTypeRequest r) {
        var type = type(code);
        type.update(r.name(), r.daysPerYear(), r.isPaid(), r.carryOverDays(), r.isActive());
        store.flush();
        return LeaveTypeDto.of(type);
    }

    private LeaveType type(String code) {
        var type = store.byCode(LeaveType.class, code(code));
        if (type == null) {
            throw typeNotFound(code);
        }
        return type;
    }

    private static DomainException typeNotFound(String code) { return HrErrors.notFound("Leave type " + code).toException(); }

    // ---- Looking

    @Transactional(readOnly = true)
    public LeaveDaysDto count(String typeCode, LocalDate from, LocalDate to, BigDecimal portion) {
        var type = type(typeCode);
        var calendar = week.calendar();
        var days = new LeaveRequest.Span(from, to, portion, null).days(type, calendar);
        var holidays = from.datesUntil(to.plusDays(1)).flatMap(d -> Stream.ofNullable(calendar.holidayOn(d)).map(h -> new HolidayDto(d, h.getName(), h.isEveryYear()))).toList();
        return new LeaveDaysDto(days, holidays);
    }

    /** Leave on any of these days, latest first. */
    @Transactional(readOnly = true)
    public List<LeaveRequestDto> list(LocalDate from, LocalDate to) {
        if (from.getYear() < 2000 || to.getYear() > 9000 || to.isBefore(from) || ChronoUnit.DAYS.between(from, to) > MAX_DAYS_LISTED) {
            throw HrErrors.invalid("Choose a first and a last day, at most 400 days apart.").toException();
        }
        return store.list(LeaveRequest.class, "select r from LeaveRequest r where r.fromDate <= ?2 and r.toDate >= ?1 order by r.fromDate desc, r.number desc", from, to).stream()
            .map(LeaveRequestDto::of).toList();
    }

    /** One's own, or anybody's for who may see all. */
    @Transactional(readOnly = true)
    public LeaveRequestDto get(UUID id) {
        var request = found(store.find(LeaveRequest.class, id));
        if (!CurrentUser.get().has(VIEW) && !isMine(request)) {
            throw notFound();
        }
        return LeaveRequestDto.of(request);
    }

    @Transactional(readOnly = true)
    public LeaveYearDto mine(int year) { return year(linked(), year); }

    @Transactional(readOnly = true)
    public LeaveYearDto of(String employeeCode, int year) { return year(HrSetupService.employee(store, employeeCode), year); }

    /** Everybody who works here in that year, with what they have left of each type in use. */
    @Transactional(readOnly = true)
    public List<EmployeeLeaveDto> balances(int year) {
        if (year < 2000 || year > 9000) {
            throw HrErrors.invalid("Choose a year.").toException();
        }
        var records = recordsOf(year);
        return staffOf(year).stream().map(e -> new EmployeeLeaveDto(e.getCode(), e.getName(), e.getDepartment(), records.balances(e))).toList();
    }

    // ---- Asking and deciding

    public LeaveRequestDto ask(AskLeaveRequest r) { return enter(linked(), r); }

    public LeaveRequestDto enter(EnterLeaveRequest r) { return enter(HrSetupService.employee(store, r.employeeCode()), r.leave()); }

    private LeaveRequestDto enter(Employee who, AskLeaveRequest r) {
        var employee = store.lock(Employee.class, who.getId()); // one at a time: two requests at once could take the same days twice
        var type = type(r.typeCode());
        if (!type.isActive()) {
            throw typeNotFound(r.typeCode());
        }
        var request = LeaveRequest.create(numbers.next("hr", "LV", "LV"), employee, type, r.span(), r.reason(), week.calendar());
        var records = recordsOf(r.from().getYear());
        // Two parts of one day go together while they are not more than the day.
        var clashing = records.requestsOf(employee).stream().filter(q -> q.counts() && q.isOn(r.from(), r.to())).toList();
        var portions = clashing.stream().map(LeaveRequest::getPortion).reduce(r.portion(), BigDecimal::add);
        if (!clashing.isEmpty() && portions.compareTo(BigDecimal.ONE) > 0) {
            throw HrErrors.leaveClash(clashing.getFirst().getNumber(), clashing.getFirst().getFromDate(), clashing.getFirst().getToDate()).toException();
        }
        var left = records.balance(employee, type).left();
        if (left != null && left.compareTo(request.getDays()) < 0) {
            throw HrErrors.leaveNotEnough(type.getName(), left, request.getDays()).toException();
        }
        approvals.apply(request, LeaveRequest.RECORD_TYPE);
        store.add(request);
        store.flush();
        return LeaveRequestDto.of(request);
    }

    /** Never one's own, also when HR entered it for them. */
    public LeaveRequestDto decide(UUID id, boolean approve, ApprovalDecisionRequest decision) {
        return change(id, r -> {
            if (r.getCancelledAt() != null) {
                throw HrErrors.leaveOver(r.getNumber()).toException();
            }
            if (isMine(r)) {
                throw HrErrors.OWN_LEAVE.toException();
            }
            if (approve) {
                ApprovalDecisionRequest.approve(r, decision);
            } else {
                ApprovalDecisionRequest.reject(r, decision);
            }
        });
    }

    /** The employee until the leave starts; HR always. */
    public LeaveRequestDto cancel(UUID id, String reason) {
        return change(id, r -> {
            if (!CurrentUser.get().has(MANAGE)) {
                if (!isMine(r)) {
                    throw notFound();
                }
                if (r.isGiven() && !r.getFromDate().isAfter(LocalDate.now(ZoneOffset.UTC))) {
                    throw HrErrors.LEAVE_STARTED.toException();
                }
            }
            r.cancel(CurrentUser.userName(), reason);
        });
    }

    private LeaveRequestDto change(UUID id, Consumer<LeaveRequest> work) {
        var request = found(store.lock(LeaveRequest.class, id));
        work.accept(request);
        store.flush();
        return LeaveRequestDto.of(request);
    }

    private static LeaveRequest found(LeaveRequest request) {
        if (request == null) {
            throw notFound();
        }
        return request;
    }

    private static DomainException notFound() { return HrErrors.notFound("The leave").toException(); }

    // ---- By hand and from year to year

    public LeaveYearDto adjust(AdjustLeaveRequest r) {
        var employee = HrSetupService.employee(store, r.employeeCode());
        store.add(LeaveAdjustment.create(employee, type(r.typeCode()), r.year(), r.days(), r.reason()));
        store.flush();
        return year(employee, r.year());
    }

    /** What is left of a year goes to the year after, up to what the type allows. Again: worked out anew. */
    public CarryOverResultDto carryOver(int year) {
        if (year < 2000 || year > LocalDate.now(ZoneOffset.UTC).getYear()) {
            throw HrErrors.invalid("Days are carried over from this year or an earlier one.").toException();
        }
        var records = recordsOf(year);
        var next = year + 1;
        var old = store.list(LeaveAdjustment.class, "select a from LeaveAdjustment a where a.year = ?1 and a.isCarryOver = true", next).stream()
            .collect(Collectors.toMap(a -> a.getEmployeeId() + " " + a.getTypeId(), Function.identity()));
        var people = 0;
        var sum = BigDecimal.ZERO;
        for (var employee : staffOf(year)) {
            if (employee.getExitDate() != null && employee.getExitDate().getYear() <= year) {
                continue;
            }
            var mine = BigDecimal.ZERO;
            for (var type : records.types()) {
                if (!type.isActive() || type.getDaysPerYear() == null) {
                    continue;
                }
                var days = records.balance(employee, type).left().max(BigDecimal.ZERO).min(type.getCarryOverDays());
                var before = old.get(employee.getId() + " " + type.getId());
                if (before != null) {
                    before.setCarryOver(days);
                } else if (days.signum() > 0) {
                    store.add(LeaveAdjustment.carryOver(employee.getId(), type.getId(), next, days));
                }
                mine = mine.add(days);
            }
            people += mine.signum() > 0 ? 1 : 0;
            sum = sum.add(mine);
        }
        store.flushOr(HrErrors.BUSY);
        return new CarryOverResultDto(people, sum);
    }

    // ---- Who and what

    /** Who the signed-in user is in HR; null when nobody. */
    Employee me() { return store.first(Employee.class, "select e from Employee e where e.userName = ?1", CurrentUser.userName().toLowerCase(Locale.ROOT)); }

    Employee linked() {
        var me = me();
        if (me == null) {
            throw HrErrors.NOT_LINKED.toException();
        }
        return me;
    }

    boolean isMe(UUID employeeId) {
        var me = me();
        return me != null && me.getId().equals(employeeId);
    }

    private boolean isMine(LeaveRequest request) { return isMe(request.getEmployeeId()); }

    private List<Employee> staffOf(int year) {
        return HrSetupService.employees(store).stream().filter(e -> e.getHireDate().getYear() <= year && (e.getExitDate() == null || e.getExitDate().getYear() >= year)).toList();
    }

    private LeaveYearDto year(Employee employee, int year) {
        if (year < 2000 || year > 9000) {
            throw HrErrors.invalid("Choose a year.").toException();
        }
        var records = recordsOf(year);
        var names = records.types().stream().collect(Collectors.toMap(LeaveType::getId, LeaveType::getName));
        return new LeaveYearDto(employee.getCode(), employee.getName(), year, records.balances(employee),
            records.adjustmentsOf(employee).stream().filter(a -> a.getDays().signum() != 0)
                .map(a -> new LeaveAdjustmentDto(names.get(a.getTypeId()), a.getDays(), a.isCarryOver(), a.getReason(), a.lastChangedBy(), a.changedAt())).toList(),
            records.requestsOf(employee).stream().map(LeaveRequestDto::of).toList());
    }

    private YearRecords recordsOf(int year) {
        return new YearRecords(year, allTypes(), store.list(LeaveAdjustment.class, "select a from LeaveAdjustment a where a.year = ?1 order by a.createdAt", year),
            store.list(LeaveRequest.class, "select r from LeaveRequest r where r.fromDate between ?1 and ?2 order by r.fromDate desc, r.number desc", LocalDate.of(year, 1, 1), LocalDate.of(year, 12, 31)));
    }

    /** Everybody's leave in one year. */
    private record YearRecords(int year, List<LeaveType> types, List<LeaveAdjustment> adjustments, List<LeaveRequest> requests) {

        List<LeaveAdjustment> adjustmentsOf(Employee e) { return adjustments.stream().filter(a -> a.getEmployeeId().equals(e.getId())).toList(); }

        List<LeaveRequest> requestsOf(Employee e) { return requests.stream().filter(r -> r.getEmployeeId().equals(e.getId())).toList(); }

        LeaveBalance balance(Employee e, LeaveType type) { return LeaveBalance.of(type, e.getHireDate(), year, adjustmentsOf(e), requestsOf(e)); }

        /** A type no longer in use stays in view where something was taken from it. */
        List<LeaveBalanceDto> balances(Employee e) {
            return types.stream().map(t -> balance(e, t)).filter(b -> b.type().isActive() || b.taken().add(b.waiting()).signum() > 0).map(LeaveBalanceDto::of).toList();
        }
    }
}
