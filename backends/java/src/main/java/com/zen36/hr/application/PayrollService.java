package com.zen36.hr.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.auditing.ApprovalDecisionRequest;
import com.zen36.infrastructure.auditing.ApprovalPolicy;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.DocumentNumbers;
import com.zen36.infrastructure.persistence.OwnTransaction;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.ledger.contracts.AccountChecks;
import com.zen36.ledger.contracts.ChartOfAccounts;
import com.zen36.ledger.contracts.PostingService.PostJournalCommand;
import com.zen36.ledger.contracts.PostingService.PostingLine;
import com.zen36.ledger.contracts.PostingService;
import com.zen36.sharedkernel.Error.DomainException;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.YearMonth;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;
import java.util.UUID;
import java.util.function.Consumer;
import java.util.stream.Collectors;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Monthly payroll: preview, create (payslips worked out and frozen), approve, then one journal dated the end of the month. The idempotency key is the run's,
 * so posting again after a lost save finds the same journal.
 */
// Not yet: bank payment file, off-cycle runs other than final pay, net pay through cash and bank.
@Service
@Transactional
public class PayrollService {

    private static final String SOURCE_MODULE = "hr";
    private static final int LIST_LIMIT = 120;

    private final Store store;
    private final DocumentNumbers numbers;
    private final AttendanceService attendance;
    private final LeavingService leaving;
    private final PostingService posting;
    private final ChartOfAccounts chart;
    private final OwnTransaction own;
    private final ApprovalPolicy approvals;
    private final Live<HrOptions> options;

    PayrollService(Store store, DocumentNumbers numbers, AttendanceService attendance, LeavingService leaving, PostingService posting, ChartOfAccounts chart, OwnTransaction own,
                   ApprovalPolicy approvals, Live<HrOptions> options) {
        this.store = store;
        this.numbers = numbers;
        this.attendance = attendance;
        this.leaving = leaving;
        this.posting = posting;
        this.chart = chart;
        this.own = own;
        this.approvals = approvals;
        this.options = options;
    }

    // ---- Looking

    /** Totals only; payslips come with a single run. */
    @Transactional(readOnly = true)
    public List<PayrollRunDto> list() {
        return store.top(PayrollRun.class, LIST_LIMIT, "select r from PayrollRun r order by r.period desc, r.number desc").stream().map(r -> PayrollRunDto.of(r, List.of(), List.of())).toList();
    }

    @Transactional(readOnly = true)
    public PayrollRunDto get(UUID id) { return PayrollRunDto.of(found(store.find(PayrollRun.class, id), id)); }

    /** One person's, newest first. */
    @Transactional(readOnly = true)
    public List<EmployeePayslipDto> listPayslips(String employeeCode) {
        return Payslips.of(store, HrSetupService.employee(store, employeeCode).getId()).stream().map(p -> {
            var r = p.getRun();
            return new EmployeePayslipDto(r.getId(), r.getNumber(), r.getPeriod(), r.getPayDate(), r.getJournalId(), r.getStatus(), PayslipDto.of(p));
        }).toList();
    }

    /** Works out a month without saving anything. */
    @Transactional(readOnly = true)
    public PayrollRunDto preview(CreatePayrollRunRequest r) {
        var who = who(r.period());
        var run = calculate("PREVIEW", r, who.employees(), null);
        return PayrollRunDto.of(run, who.held(), run.getPayslips());
    }

    // ---- A month

    public PayrollRunDto create(CreatePayrollRunRequest r) {
        accounts();
        var number = numbers.next("hr", "PAY", "PAY"); // the counter row stays locked, so two users cannot both make the same month
        if (store.first(PayrollRun.class, "select r from PayrollRun r where r.period = ?1 and r.departureId is null and r.status <> ?2", r.period(), ApprovalStatus.Rejected) != null) {
            throw HrErrors.runExists(r.period()).toException();
        }
        return PayrollRunDto.of(save(calculate(number, r, who(r.period()).employees(), null)));
    }

    private PayrollRun save(PayrollRun run) {
        approvals.apply(run, PayrollRun.RECORD_TYPE);
        store.add(run);
        store.flush();
        postIfApproved(run);
        return run;
    }

    public PayrollRunDto approve(UUID id, ApprovalDecisionRequest decision) {
        return change(id, run -> {
            ApprovalDecisionRequest.approve(run, decision);
            postIfApproved(run);
        });
    }

    public PayrollRunDto reject(UUID id, ApprovalDecisionRequest decision) { return change(id, run -> ApprovalDecisionRequest.reject(run, decision)); }

    /** Again, after the ledger refused it. Refused once more: saved, with the reason in postingError. */
    public PayrollRunDto post(UUID id) {
        return change(id, run -> {
            if (!run.isReadyToPost()) {
                throw HrErrors.notPostable(run.getNumber()).toException();
            }
            postIfApproved(run);
        });
    }

    private PayrollRunDto change(UUID id, Consumer<PayrollRun> work) {
        var run = found(store.lock(PayrollRun.class, id), id);
        work.accept(run);
        store.flush();
        return PayrollRunDto.of(run);
    }

    private static PayrollRun found(PayrollRun run, UUID id) {
        if (run == null) {
            throw HrErrors.runNotFound(id).toException();
        }
        return run;
    }

    private PayrollRun calculate(String number, CreatePayrollRunRequest r, List<Employee> employees, PayrollRun.FinalPay finalPay) {
        if (r.period().getDayOfMonth() != 1 || r.period().getYear() < 2000 || r.period().getYear() > 9000) {
            throw HrErrors.PERIOD_INVALID.toException();
        }
        var o = options.get();
        return PayrollRun.create(number, r.period(), r.payDate(), employees, HrSetupService.payItems(store), attendance.payDays(r.period()),
            new PayrollCalculator.Rounding(o.amountDecimals(), o.limitDeductions()), finalPay);
    }

    private record Who(List<Employee> employees, List<String> held) { }

    /** Whom a month's payroll pays, and the names of those whose pay waits. Who had it as final pay is not paid twice. */
    private Who who(LocalDate period) {
        var departures = store.list(Departure.class, "select d from Departure d");
        var paid = Set.copyOf(store.list(UUID.class, "select r.departureId from PayrollRun r where r.period = ?1 and r.departureId is not null and r.status <> ?2", period, ApprovalStatus.Rejected));
        var held = departures.stream().filter(d -> d.holds(period)).map(Departure::getEmployeeId).collect(Collectors.toSet());
        var done = departures.stream().filter(d -> paid.contains(d.getId())).map(Departure::getEmployeeId).collect(Collectors.toSet());
        var open = HrSetupService.employees(store).stream().filter(e -> !done.contains(e.getId())).toList();
        return new Who(open.stream().filter(e -> !held.contains(e.getId())).toList(), open.stream().filter(e -> held.contains(e.getId()) && e.isActiveIn(period)).map(Employee::getName).toList());
    }

    // ---- Final pay

    /** One run per month held, less what was not given back. Each waits for approval like every payroll. */
    public LeavingDto finalPay(UUID departureId, FinalPayRequest r) {
        accounts();
        var departure = leaving.locked(departureId);
        var before = Payslips.of(store, departure.getEmployeeId());
        var months = leaving.toPay(departure, before);
        if (months.isEmpty()) {
            throw HrErrors.NOTHING_TO_PAY.toException();
        }
        var charges = charges(departure, LeavingService.recovered(departure, before));
        var employee = leaving.employee(departure);
        for (var month : months) {
            var run = calculate(numbers.next("hr", "PAY", "PAY"), new CreatePayrollRunRequest(month, r.payDate()), List.of(employee), new PayrollRun.FinalPay(departureId, charges));
            save(run);
            charges = after(charges, run.getPayslips().stream().map(Payslip::charges).reduce(BigDecimal.ZERO, BigDecimal::add));
        }
        return leaving.dto(departure);
    }

    /** What is still to be taken: another month's final pay may have taken some already. */
    private List<PayCharge> charges(Departure departure, BigDecimal taken) {
        if (departure.getClearedAt() == null || departure.charged().isEmpty()) {
            return List.of();
        }
        var account = clean(options.get().notReturnedAccountCode());
        if (account == null) {
            throw HrErrors.CHARGE_ACCOUNT_NOT_SET.toException();
        }
        HrSetupService.ACCOUNTS.check(chart, new AccountChecks.Wanted(account, List.of("Income")));
        return after(departure.charged().stream().map(i -> new PayCharge(i.getName(), i.getAmount(), account)).toList(), taken);
    }

    /** The rest, once so much was taken from the first on. */
    private static List<PayCharge> after(List<PayCharge> charges, BigDecimal taken) {
        var rest = new ArrayList<PayCharge>();
        for (var c : charges) {
            var off = taken.min(c.amount());
            taken = taken.subtract(off);
            if (off.compareTo(c.amount()) < 0) {
                rest.add(new PayCharge(c.name(), c.amount().subtract(off), c.accountCode()));
            }
        }
        return rest;
    }

    // ---- The ledger

    private record Accounts(String salaries, String netPay) { }

    private Accounts accounts() {
        var salaries = clean(options.get().salariesExpenseAccountCode());
        var netPay = clean(options.get().netPayAccountCode());
        if (salaries == null || netPay == null) {
            throw HrErrors.PAYROLL_ACCOUNTS_NOT_SET.toException();
        }
        HrSetupService.ACCOUNTS.check(chart, new AccountChecks.Wanted(salaries, List.of("Expense")), new AccountChecks.Wanted(netPay, List.of("Liability")));
        return new Accounts(salaries, netPay);
    }

    /** Final pay is booked when it is due, not in its month: that is often closed by then. */
    private void postIfApproved(PayrollRun run) {
        if (!run.isReadyToPost()) {
            return;
        }
        var accounts = accounts();
        var isFinal = run.getDepartureId() != null;
        var lines = run.bookings(accounts.salaries(), accounts.netPay()).stream().map(b -> new PostingLine(b.account(), b.debit(), b.credit(), null)).toList();
        var command = new PostJournalCommand(isFinal ? run.getPayDate() : run.lastDay(), run.getNumber(), (isFinal ? "Final pay " : "Payroll ") + YearMonth.from(run.getPeriod()), lines, SOURCE_MODULE,
            "hr:" + PayrollRun.RECORD_TYPE + ":" + run.getId().toString().replace("-", ""));
        try {
            run.markPosted(own.run(() -> posting.post(command)).journalId());
        } catch (DomainException refused) {
            run.markPostingFailed(refused.error().message());
        }
        store.flush();
    }
}
