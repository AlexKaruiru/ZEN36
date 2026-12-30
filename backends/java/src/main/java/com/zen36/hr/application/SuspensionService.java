package com.zen36.hr.application;

import com.zen36.hr.application.StaffContractDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.persistence.DocumentNumbers;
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
import java.util.UUID;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Suspensions. Payroll, the clock and {@link StaffSignInGate} go by them. */
// Not yet: paying back what was withheld when nothing is found (a fixed pay item does it by hand).
@Service
@Transactional
public class SuspensionService {

    private final Store store;
    private final DocumentNumbers numbers;
    private final LeaveService leave;
    private final Live<HrOptions> options;

    SuspensionService(Store store, DocumentNumbers numbers, LeaveService leave, Live<HrOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.leave = leave;
        this.options = options;
    }

    @Transactional(readOnly = true)
    public List<SuspensionRowDto> list() {
        return store.list(Suspension.class, "select s from Suspension s order by s.fromDate desc, s.number desc").stream().map(s -> new SuspensionRowDto(s.getId(), s.getNumber(), s.getEmployeeCode(),
            s.getEmployeeName(), s.getFromDate(), s.getExpectedUntil(), s.getEndedOn(), s.getPayPercent(), s.state(today()), s.getOutcome())).toList();
    }

    @Transactional(readOnly = true)
    public SuspensionDto get(UUID id) { return dto(found(store.find(Suspension.class, id))); }

    public SuspensionDto suspend(SuspendRequest r) {
        var employee = HrSetupService.employee(store, r.employeeCode());
        checkNotMe(employee.getId());
        store.lock(Employee.class, employee.getId());
        var others = store.list(Suspension.class, "select s from Suspension s where s.employeeId = ?1", employee.getId());
        var made = Suspension.create(numbers.next("hr", "SUS", "SUS"), employee, others, r.fromDate(), r.terms());
        store.add(made);
        store.flush();
        return dto(made);
    }

    public SuspensionDto change(UUID id, ChangeSuspensionRequest r) {
        return with(id, s -> {
            if (r.payPercent() != s.getPayPercent() && months(s).stream().anyMatch(SuspensionMonthDto::counted)) {
                throw HrErrors.SUSPENSION_PAY_FIXED.toException();
            }
            s.change(r.terms());
        });
    }

    /** The last day of it, and what came out. */
    public SuspensionDto end(UUID id, EndSuspensionRequest r) { return with(id, s -> s.end(r.endedOn(), r.outcome(), r.note(), CurrentUser.userName(), today())); }

    /** Entered by mistake. */
    public SuspensionDto cancel(UUID id, CancelRecordRequest r) { return with(id, s -> s.cancel(r.reason(), CurrentUser.userName())); }

    private SuspensionDto with(UUID id, Consumer<Suspension> work) {
        var suspension = found(store.lock(Suspension.class, id));
        checkNotMe(suspension.getEmployeeId());
        work.accept(suspension);
        store.flush();
        return dto(suspension);
    }

    private void checkNotMe(UUID employeeId) {
        if (leave.isMe(employeeId)) {
            throw HrErrors.OWN_RECORD.toException();
        }
    }

    private static Suspension found(Suspension suspension) {
        if (suspension == null) {
            throw HrErrors.notFound("The suspension").toException();
        }
        return suspension;
    }

    /** The payslips made for its months. A month can have none cut: its payroll was made first. */
    private List<SuspensionMonthDto> months(Suspension s) {
        var first = s.getFromDate().withDayOfMonth(1);
        return Payslips.of(store, s.getEmployeeId()).stream().filter(p -> Payslips.counts(p) && !p.getRun().getPeriod().isBefore(first)
                && (s.getEndedOn() == null || !p.getRun().getPeriod().isAfter(s.getEndedOn())))
            .sorted(Comparator.comparing((Payslip p) -> p.getRun().getPeriod()).thenComparing(p -> p.getRun().getNumber()))
            .map(p -> new SuspensionMonthDto(p.getRun().getPeriod(), p.getRun().getNumber(), p.getSuspendedDays(), withheld(p), !p.getRun().getCreatedAt().isBefore(s.getCreatedAt()))).toList();
    }

    private BigDecimal withheld(Payslip p) {
        return p.getSuspendedDays().signum() == 0 ? BigDecimal.ZERO
            : p.getFullBasic().multiply(p.getSuspendedDays()).divide(p.getWorkingDays(), options.get().amountDecimals(), RoundingMode.HALF_UP);
    }

    private SuspensionDto dto(Suspension s) {
        return new SuspensionDto(s.getId(), s.getNumber(), s.getEmployeeCode(), s.getEmployeeName(), s.getFromDate(), s.getExpectedUntil(), s.getEndedOn(), s.getPayPercent(), s.isCloseSignIn(),
            s.getReason(), s.state(today()), s.getOutcome(), s.getEndNote(), months(s), s.getCreatedBy(), s.getEndedAt(), s.getEndedBy(), s.getCancelledAt(), s.getCancelledBy(),
            s.getCancelReason());
    }

    private LocalDate today() { return options.get().dayOf(OffsetDateTime.now(ZoneOffset.UTC)); }
}
