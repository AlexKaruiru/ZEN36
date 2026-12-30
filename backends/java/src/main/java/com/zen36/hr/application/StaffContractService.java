package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;

import com.zen36.hr.application.StaffContractDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.UUID;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Contracts, renewals and probation. */
@Service
@Transactional
public class StaffContractService {

    private static final Comparator<StaffContract> BY_START = Comparator.comparing(StaffContract::getStartsOn);

    private final Store store;
    private final DocumentNumbers numbers;
    private final LeaveService leave;
    private final Live<HrOptions> options;

    StaffContractService(Store store, DocumentNumbers numbers, LeaveService leave, Live<HrOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.leave = leave;
        this.options = options;
    }

    /** employeeCode null: of everybody. */
    @Transactional(readOnly = true)
    public StaffContractsDto list(String employeeCode) {
        var only = clean(employeeCode) == null ? null : code(employeeCode);
        var staff = HrSetupService.employees(store).stream().filter(e -> only == null || e.getCode().equals(only)).toList();
        var byPerson = store.list(StaffContract.class, "select c from StaffContract c").stream().collect(Collectors.groupingBy(StaffContract::getEmployeeId));
        var files = store.list(ContractFile.class, "select f from ContractFile f where f.contractId is not null order by f.createdAt").stream().collect(Collectors.groupingBy(ContractFile::getContractId));
        var rows = staff.stream().flatMap(e -> byPerson.getOrDefault(e.getId(), List.of()).stream().map(c -> dto(c, e, byPerson.get(e.getId()), files.getOrDefault(c.getId(), List.of()))))
            .sorted(Comparator.comparing(StaffContractDto::startsOn).thenComparing(StaffContractDto::number).reversed()).toList();
        var without = staff.stream().filter(e -> isHere(e) && latest(byPerson.getOrDefault(e.getId(), List.of())) == null)
            .map(e -> new StaffWithoutContractDto(e.getCode(), e.getName(), e.getHireDate())).toList();
        return new StaffContractsDto(rows, without, options.get().remindDays(), options.get().mostProbationMonths());
    }

    /** The first contract, or the next one: a renewal or new terms. */
    public StaffContractDto add(AddStaffContractRequest r) {
        var employee = locked(HrSetupService.employee(store, r.employeeCode()));
        var all = of(employee);
        var made = StaffContract.create(numbers.next("hr", "CON", "CON"), employee, latest(all), r.terms(), options.get().mostProbationMonths());
        store.add(made);
        store.flush();
        all.add(made);
        return dto(made, employee, all, List.of());
    }

    public StaffContractDto change(UUID id, ChangeStaffContractRequest r) {
        return withLatest(id, (c, employee, before) -> c.change(employee, before, r.terms(), options.get().mostProbationMonths()));
    }

    /** The probation is passed. */
    public StaffContractDto confirm(UUID id, ConfirmStaffContractRequest r) { return withLatest(id, (c, employee, before) -> c.confirm(r.confirmedOn(), CurrentUser.userName(), today())); }

    /** Entered by mistake. */
    public StaffContractDto cancel(UUID id, CancelRecordRequest r) { return withLatest(id, (c, employee, before) -> c.cancel(r.reason(), CurrentUser.userName())); }

    private interface Work {
        void on(StaffContract contract, Employee employee, StaffContract before);
    }

    private StaffContractDto withLatest(UUID id, Work work) {
        var contract = store.find(StaffContract.class, id);
        if (contract == null) {
            throw HrErrors.notFound("The contract").toException();
        }
        var employee = locked(store.find(Employee.class, contract.getEmployeeId()));
        contract = store.lock(StaffContract.class, id);
        var all = of(employee);
        if (contract.counts() && contract != latest(all)) {
            throw HrErrors.contractClosed(contract.getNumber()).toException();
        }
        work.on(contract, employee, latest(all.stream().filter(c -> !c.getId().equals(id)).toList()));
        store.flush();
        return dto(contract, employee, all, store.list(ContractFile.class, "select f from ContractFile f where f.contractId = ?1 order by f.createdAt", id));
    }

    /** One at a time per person, and not for oneself. */
    private Employee locked(Employee employee) {
        if (leave.isMe(employee.getId())) {
            throw HrErrors.OWN_RECORD.toException();
        }
        return store.lock(Employee.class, employee.getId());
    }

    private List<StaffContract> of(Employee employee) { return new ArrayList<>(store.list(StaffContract.class, "select c from StaffContract c where c.employeeId = ?1", employee.getId())); }

    private static StaffContract latest(List<StaffContract> all) { return all.stream().filter(StaffContract::counts).max(BY_START).orElse(null); }

    private StaffContractDto dto(StaffContract c, Employee e, List<StaffContract> all, List<ContractFile> files) {
        var next = c.counts() ? all.stream().filter(n -> n.counts() && n.getStartsOn().isAfter(c.getStartsOn())).min(BY_START).orElse(null) : null;
        var state = c.state(next, e.getExitDate(), today());
        var isLatest = c == latest(all);
        return new StaffContractDto(c.getId(), c.getNumber(), c.getEmployeeCode(), e.getName(), c.getKind(), c.getStartsOn(), c.getEndsOn(), c.lastDay(next, e.getExitDate()), c.getProbationEndsOn(),
            c.getConfirmedOn(), c.getConfirmedBy(), c.getNote(), state, isLatest, isLatest && state == StaffContractState.Ended && isHere(e), c.getCreatedBy(), c.getCancelledAt(),
            c.getCancelledBy(), c.getCancelReason(), files.stream().map(ContractFileService::dto).toList());
    }

    /** Has not left. */
    private boolean isHere(Employee e) { return e.getExitDate() == null || !e.getExitDate().isBefore(today()); }

    record ToDecide(StaffContract contract, LocalDate due, boolean probation) { }

    /** What somebody has to decide on: how a probation went, and what comes after a contract. Not for who leaves anyway. */
    @Transactional(readOnly = true)
    List<ToDecide> toDecide(LocalDate today) {
        var last = today.plusDays(options.get().remindDays());
        var due = new ArrayList<ToDecide>();
        store.list(StaffContract.class, "select c from StaffContract c where c.cancelledAt is null and c.employeeId in (select e.id from Employee e where e.exitDate is null)").stream()
            .collect(Collectors.groupingBy(StaffContract::getEmployeeId)).values().forEach(all -> {
                var c = latest(all);
                if (c.getEndsOn() != null && !c.getEndsOn().isAfter(last)) {
                    due.add(new ToDecide(c, c.getEndsOn(), false));
                }
                if (c.waitsForConfirmation() && !c.getProbationEndsOn().isAfter(last)) {
                    due.add(new ToDecide(c, c.getProbationEndsOn(), true));
                }
            });
        return due;
    }

    private LocalDate today() { return options.get().dayOf(OffsetDateTime.now(ZoneOffset.UTC)); }
}
