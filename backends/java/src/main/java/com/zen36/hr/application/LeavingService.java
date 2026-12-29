package com.zen36.hr.application;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.Period;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.Objects;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Notice, clearance, and what is then due. {@link PayrollService} makes the final pay. */
@Service
@Transactional
public class LeavingService {

    private static final int MAX_CHECKS = 100;

    private final Store store;
    private final DocumentNumbers numbers;
    private final LeaveService leave;
    private final Live<HrOptions> options;

    LeavingService(Store store, DocumentNumbers numbers, LeaveService leave, Live<HrOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.leave = leave;
        this.options = options;
    }

    // ---- What everybody has to clear

    @Transactional(readOnly = true)
    public LeavingSetupDto setup() { return new LeavingSetupDto(options.get().holdPayOnNotice(), checks().stream().map(c -> new ClearanceCheckDto(c.getArea(), c.getName())).toList()); }

    private List<ClearanceCheck> checks() { return store.list(ClearanceCheck.class, "select c from ClearanceCheck c order by c.lineNo"); }

    public LeavingSetupDto setChecks(SetClearanceChecksRequest r) {
        if (r.checks() == null || r.checks().size() > MAX_CHECKS) {
            throw HrErrors.invalid("Give the whole list, at most 100 lines.").toException();
        }
        var made = new ArrayList<ClearanceCheck>();
        r.checks().forEach(c -> made.add(ClearanceCheck.create(made.size() + 1, c.area(), c.name())));
        checks().forEach(store::remove);
        store.flush();
        made.forEach(store::add);
        store.flush();
        return setup();
    }

    // ---- Notices

    @Transactional(readOnly = true)
    public List<LeavingRowDto> list() {
        return store.list(Departure.class, "select d from Departure d order by d.lastDay desc, d.number desc").stream().map(d -> new LeavingRowDto(d.getId(), d.getNumber(), d.getEmployeeCode(),
            d.getEmployeeName(), d.getReason(), d.getNoticeOn(), d.getLastDay(), d.getHoldFrom(), state(d), (int) d.getItems().stream().filter(i -> i.getState() == ClearanceState.Open).count())).toList();
    }

    @Transactional(readOnly = true)
    public LeavingDto get(UUID id) { return dto(found(store.find(Departure.class, id))); }

    /** Enters a notice; the employee gets the last day. */
    public LeavingDto enter(EnterNoticeRequest r) {
        var employee = HrSetupService.employee(store, r.employeeCode());
        var exists = HrErrors.noticeExists(employee.getName());
        if (employee.isHasGivenNotice()) {
            throw exists.toException();
        }
        var checks = checks();
        var departure = Departure.create(numbers.next("hr", "LEA", "LEA"), employee, r.reason(), r.noticeOn(), new Departure.Terms(r.lastDay(), r.holdFrom(), r.note()), checks);
        store.add(departure);
        store.flushOr(exists);
        return dto(departure);
    }

    /** From when pay waits can change until the payroll of those months was made: everybody else was paid by then. */
    public LeavingDto change(UUID id, ChangeNoticeRequest r) {
        return with(id, d -> {
            if (!Objects.equals(r.holdFrom(), d.getHoldFrom())) {
                var first = Stream.of(d.getHoldFrom(), r.holdFrom()).flatMap(Stream::ofNullable).min(Comparator.naturalOrder()).orElseThrow();
                if (store.first(PayrollRun.class, "select r from PayrollRun r where r.departureId is null and r.status <> ?1 and r.period >= ?2", ApprovalStatus.Rejected, first) != null) {
                    throw HrErrors.HOLD_FIXED.toException();
                }
            }
            d.change(employee(d), new Departure.Terms(r.lastDay(), r.holdFrom(), r.note()));
        });
    }

    /** They stay after all. */
    public LeavingDto withdraw(UUID id, WithdrawNoticeRequest r) { return with(id, d -> d.withdraw(employee(d), r.reason(), CurrentUser.userName())); }

    public LeavingDto addItem(UUID id, ClearanceCheckDto r) { return with(id, d -> d.addItem(r.area(), r.name())); }

    public LeavingDto decide(UUID id, UUID itemId, DecideClearanceRequest r) { return with(id, d -> d.decide(itemId, r.state(), r.amount(), r.note(), CurrentUser.userName())); }

    /** All is settled: what is due can be paid. */
    public LeavingDto clear(UUID id) { return with(id, d -> d.clear(CurrentUser.userName(), today())); }

    /** Not for oneself. */
    private LeavingDto with(UUID id, Consumer<Departure> work) {
        var departure = locked(id);
        if (leave.isMe(departure.getEmployeeId())) {
            throw HrErrors.OWN_LEAVING.toException();
        }
        work.accept(departure);
        store.flush();
        return dto(departure);
    }

    // ---- For the final pay

    Departure locked(UUID id) { return found(store.lock(Departure.class, id)); }

    private static Departure found(Departure departure) {
        if (departure == null) {
            throw HrErrors.notFound("The leaving record").toException();
        }
        return departure;
    }

    Employee employee(Departure d) { return store.find(Employee.class, d.getEmployeeId()); }

    /**
     * Months held and not paid: all up to the last day once cleared; for whoever stays after all, those the others were paid for meanwhile (the next payroll
     * has them again).
     */
    List<LocalDate> toPay(Departure d, List<Payslip> own) {
        var from = d.getHoldFrom();
        if (from == null || (d.getClearedAt() == null && d.getWithdrawnAt() == null)) {
            return List.of();
        }
        var paid = own.stream().filter(Payslips::counts).map(p -> p.getRun().getPeriod()).collect(Collectors.toSet());
        if (d.getWithdrawnAt() != null) {
            return store.list(LocalDate.class, "select r.period from PayrollRun r where r.departureId is null and r.status <> ?1 and r.period between ?2 and ?3 and r.createdAt <= ?4 order by r.period",
                ApprovalStatus.Rejected, from, options.get().dayOf(d.getWithdrawnAt()), d.getWithdrawnAt()).stream().filter(p -> !paid.contains(p)).toList();
        }
        return from.datesUntil(d.getLastDay().plusDays(1), Period.ofMonths(1)).filter(p -> !paid.contains(p)).toList();
    }

    /** What earlier final pay took for things not given back. */
    static BigDecimal recovered(Departure d, List<Payslip> own) {
        return own.stream().filter(p -> d.getId().equals(p.getRun().getDepartureId()) && Payslips.counts(p)).map(Payslip::charges).reduce(BigDecimal.ZERO, BigDecimal::add);
    }

    LeavingDto dto(Departure d) {
        var own = Payslips.of(store, d.getEmployeeId());
        var recovered = recovered(d, own);
        var toPay = toPay(d, own);
        var charges = d.chargesTotal();
        return new LeavingDto(d.getId(), d.getNumber(), d.getEmployeeCode(), d.getEmployeeName(), d.getReason(), d.getNoticeOn(), d.getLastDay(), d.getHoldFrom(), d.getNote(), state(d),
            d.getItems().stream().map(ClearanceItemDto::of).toList(), charges, recovered, d.getClearedAt() != null && toPay.isEmpty() ? charges.subtract(recovered) : BigDecimal.ZERO, toPay,
            own.stream().map(Payslip::getRun).filter(r -> d.getId().equals(r.getDepartureId())).sorted(Comparator.comparing(PayrollRun::getNumber))
                .map(r -> new FinalRunDto(r.getId(), r.getNumber(), r.getPeriod(), r.getStatus(), r.isPosted(), r.getNetTotal())).toList(),
            d.getCreatedBy(), d.getClearedAt(), d.getClearedBy(), d.getWithdrawnAt(), d.getWithdrawnBy(), d.getWithdrawReason());
    }

    private LeavingState state(Departure d) {
        if (d.getWithdrawnAt() != null) {
            return LeavingState.Withdrawn;
        }
        if (d.getClearedAt() != null) {
            return LeavingState.Cleared;
        }
        return d.getLastDay().isBefore(today()) ? LeavingState.Clearing : LeavingState.Serving;
    }

    private LocalDate today() { return options.get().dayOf(OffsetDateTime.now(ZoneOffset.UTC)); }
}
