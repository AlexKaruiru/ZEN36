package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.application.StaffContractDtos.RehireRequest;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.ledger.contracts.AccountChecks;
import com.zen36.ledger.contracts.ChartOfAccounts;
import java.util.ArrayList;
import java.util.List;
import java.util.function.Consumer;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Pay items (with dated rate versions) and employees. Changes are audited; they take effect on the next run. */
@Service
@Transactional
public class HrSetupService {

    static final AccountChecks ACCOUNTS = new AccountChecks(HrErrors::accountNotFound, HrErrors::accountInactive, HrErrors::accountWrongType);
    private static final List<String> EXPENSE = List.of("Expense");
    private static final List<String> LIABILITY = List.of("Liability");

    private final Store store;
    private final ChartOfAccounts chart;

    HrSetupService(Store store, ChartOfAccounts chart) {
        this.store = store;
        this.chart = chart;
    }

    @Transactional(readOnly = true)
    public List<PayAccountDto> listAccounts() { return chart.activeAccounts().stream().map(a -> new PayAccountDto(a.code(), a.name(), a.type())).toList(); }

    // ---- Pay items

    @Transactional(readOnly = true)
    public List<PayItemDto> listPayItems() { return payItems(store).stream().map(PayItemDto::of).toList(); }

    static List<PayItem> payItems(Store store) { return store.list(PayItem.class, "select i from PayItem i order by i.code"); }

    @Transactional(readOnly = true)
    public PayItemDto getPayItem(String code) { return PayItemDto.of(payItem(code)); }

    public PayItemDto createPayItem(CreatePayItemRequest r) {
        var item = PayItem.create(r.code(), r.name(), new PayItem.Rule(r.kind(), r.method(), r.basis(), r.taxable(), r.reducesTaxable(), r.appliesToAll()), r.sequence(), r.expenseAccountCode(),
            r.liabilityAccountCode(), r.byDaysPaid(), r.tax());
        checkAccounts(item);
        store.add(item);
        store.flushOr(HrErrors.payItemExists(item.getCode()));
        return PayItemDto.of(item);
    }

    /** Name, order and accounts, from the next run on. */
    public PayItemDto updatePayItem(String code, UpdatePayItemRequest r) {
        return change(code, i -> {
            i.update(r.name(), r.sequence(), r.expenseAccountCode(), r.liabilityAccountCode(), r.byDaysPaid(), r.tax());
            checkAccounts(i);
        });
    }

    public PayItemDto addPayItemRate(String code, AddPayItemRateRequest r) { return change(code, i -> i.addRate(r.effectiveFrom(), r.terms())); }

    public PayItemDto setPayItemActive(String code, boolean active) { return change(code, i -> i.setActive(active)); }

    private PayItemDto change(String code, Consumer<PayItem> change) {
        var item = payItem(code);
        change.accept(item);
        store.flush();
        return PayItemDto.of(item);
    }

    private PayItem payItem(String code) {
        var item = store.byCode(PayItem.class, code(code));
        if (item == null) {
            throw HrErrors.payItemNotFound(code(code)).toException();
        }
        return item;
    }

    private void checkAccounts(PayItem item) {
        var wanted = new ArrayList<AccountChecks.Wanted>();
        if (item.getExpenseAccountCode() != null) {
            wanted.add(new AccountChecks.Wanted(item.getExpenseAccountCode(), EXPENSE));
        }
        if (item.getLiabilityAccountCode() != null) {
            wanted.add(new AccountChecks.Wanted(item.getLiabilityAccountCode(), LIABILITY));
        }
        ACCOUNTS.check(chart, wanted.toArray(AccountChecks.Wanted[]::new));
    }

    /** The missing ones of {@link KenyanPayItems}, with the rates in force. Answers with those added. */
    public List<PayItemDto> addKenyanItems(AddKenyanItemsRequest r) {
        var have = payItems(store);
        var made = KenyanPayItems.missing(r, have);
        made.forEach(i -> {
            checkAccounts(i);
            store.add(i);
        });
        store.flushOr(HrErrors.BUSY);
        return made.stream().map(PayItemDto::of).toList();
    }

    // ---- Employees

    @Transactional(readOnly = true)
    public List<EmployeeDto> listEmployees() { return employees(store).stream().map(EmployeeDto::of).toList(); }

    static List<Employee> employees(Store store) { return store.list(Employee.class, "select e from Employee e order by e.code"); }

    @Transactional(readOnly = true)
    public EmployeeDto getEmployee(String code) { return EmployeeDto.of(employee(store, code)); }

    static Employee employee(Store store, String code) {
        var employee = store.byCode(Employee.class, code(code));
        if (employee == null) {
            throw HrErrors.employeeNotFound(code(code)).toException();
        }
        return employee;
    }

    public EmployeeDto createEmployee(CreateEmployeeRequest r) {
        var employee = Employee.create(r.code(), r.name(), r.department(), r.jobTitle(), r.hireDate(), r.exitDate(), r.basicSalary());
        if (store.byCode(Employee.class, employee.getCode()) != null) {
            throw HrErrors.employeeExists(employee.getCode()).toException();
        }
        store.add(employee);
        store.flushOr(HrErrors.employeeExists(employee.getCode()));
        return EmployeeDto.of(employee);
    }

    public EmployeeDto updateEmployee(String code, UpdateEmployeeRequest r) {
        var employee = employee(store, code);
        employee.update(r.name(), r.department(), r.jobTitle(), r.exitDate(), r.basicSalary(), r.hireDate());
        store.flush();
        return EmployeeDto.of(employee);
    }

    /** Somebody who left comes back, with a new staff number that points to the old one. */
    public EmployeeDto rehire(String code, RehireRequest r) {
        var old = employee(store, code);
        var again = store.first(Employee.class, "select e from Employee e where e.previousCode = ?1", old.getCode());
        if (again != null) {
            throw HrErrors.alreadyBack(again.getCode()).toException();
        }
        var back = Employee.rehire(old, r.code(), r.department(), r.jobTitle(), r.hireDate(), r.basicSalary());
        if (store.byCode(Employee.class, back.getCode()) != null) {
            throw HrErrors.employeeExists(back.getCode()).toException();
        }
        old.letGo();
        store.flush();
        store.add(back);
        store.flushOr(HrErrors.BUSY);
        return EmployeeDto.of(back);
    }

    /** Somebody hired again has a new record with the same numbers: only those who have not left count as others. */
    public EmployeeDto setTaxNumbers(String code, TaxNumbersDto r) {
        var employee = employee(store, code);
        var others = employees(store).stream().filter(e -> !e.getId().equals(employee.getId()) && e.getExitDate() == null).toList();
        employee.setTaxNumbers(r.kraPin(), r.idNumber(), r.nssfNumber(), r.shaNumber());
        if (employee.getExitDate() == null && others.stream().anyMatch(e -> isSame(e.getKraPin(), employee.getKraPin()) || isSame(e.getIdNumber(), employee.getIdNumber()))) {
            throw HrErrors.TAX_NUMBER_TAKEN.toException();
        }
        store.flush();
        return EmployeeDto.of(employee);
    }

    private static boolean isSame(String a, String b) { return a != null && a.equals(b); }

    public EmployeeDto setEmployeePayItems(String code, SetEmployeePayItemsRequest r) {
        var employee = employee(store, code);
        var chosen = (r.items() == null ? List.<EmployeePayItemRequest>of() : r.items()).stream().map(l -> new Employee.Assignment(payItem(l.payItemCode()), l.amount())).toList();
        employee.setPayItems(chosen);
        store.flush();
        return EmployeeDto.of(employee);
    }
}
