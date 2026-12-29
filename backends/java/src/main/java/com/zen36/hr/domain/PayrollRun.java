package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.UUID;
import java.util.function.Function;
import java.util.stream.Stream;
import org.hibernate.annotations.SQLRestriction;

/**
 * One month's payroll (approval per policy "hr.payroll_run"). Payslips are worked out when the run is made and never change; to correct, reject the run
 * and make it again. Once approved it posts one journal: Dr salaries (basic), Dr earning and employer-cost expense accounts; Cr deduction and
 * employer-cost liabilities, Cr net pay payable. What the ledger refuses is kept in postingError, and /post tries again.
 */
@Entity
@Table(name = "payroll_runs", schema = "hr")
@SQLRestriction("is_deleted = false")
public class PayrollRun extends ApprovableEntity {

    public static final String RECORD_TYPE = "hr.payroll_run";
    private static final int POSTING_ERROR_MAX_LENGTH = 500;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    /** First day of the month paid. */
    @Column(name = "period", nullable = false)
    private LocalDate period;

    @Column(name = "pay_date", nullable = false)
    private LocalDate payDate;

    /** The final pay of one person who left (Departure), not the month of everybody. */
    @Column(name = "departure_id")
    private UUID departureId;

    @Column(name = "gross_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal grossTotal = BigDecimal.ZERO;

    @Column(name = "deductions_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal deductionsTotal = BigDecimal.ZERO;

    @Column(name = "employer_cost_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal employerCostTotal = BigDecimal.ZERO;

    @Column(name = "net_total", nullable = false, precision = 19, scale = 4)
    private BigDecimal netTotal = BigDecimal.ZERO;

    @Column(name = "journal_id")
    private UUID journalId;

    @Column(name = "posting_error", length = 500)
    private String postingError;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("employeeCode")
    private List<Payslip> payslips = new ArrayList<>();

    protected PayrollRun() { }

    /** departureId: for the final pay of one person; charges come off it. */
    public record FinalPay(UUID departureId, List<PayCharge> charges) { }

    /** finalPay null: the month of everybody. */
    public static PayrollRun create(String number, LocalDate period, LocalDate payDate, List<Employee> employees, List<PayItem> items, Function<Employee, PayDays> daysOf,
                                    PayrollCalculator.Rounding rounding, FinalPay finalPay) {
        if (period.getDayOfMonth() != 1 || payDate.isBefore(period)) {
            throw HrErrors.PERIOD_INVALID.toException();
        }
        var run = new PayrollRun();
        run.number = number;
        run.period = period;
        run.payDate = payDate;
        run.departureId = finalPay == null ? null : finalPay.departureId();
        var calculator = new PayrollCalculator(items, run.lastDay(), rounding, finalPay == null ? List.of() : finalPay.charges());
        employees.stream().filter(e -> e.isActiveIn(period)).sorted(Comparator.comparing(Employee::getCode)).forEach(e -> run.payslips.add(calculator.payslip(run, e, daysOf.apply(e))));
        if (run.payslips.isEmpty()) {
            throw HrErrors.NO_EMPLOYEES.toException();
        }
        run.grossTotal = run.sum(Payslip::getGross);
        run.deductionsTotal = run.sum(Payslip::getDeductions);
        run.employerCostTotal = run.sum(Payslip::getEmployerCost);
        run.netTotal = run.sum(Payslip::getNet);
        return run;
    }

    private BigDecimal sum(Function<Payslip, BigDecimal> amount) { return payslips.stream().map(amount).reduce(BigDecimal.ZERO, BigDecimal::add); }

    /** The last day of the month. */
    public LocalDate lastDay() { return period.plusMonths(1).minusDays(1); }

    /** One side of an account in the journal. */
    public record Booking(String account, BigDecimal debit, BigDecimal credit) { }

    /** They balance: one per account and side. */
    public List<Booking> bookings(String salariesAccount, String netPayAccount) {
        var debits = new LinkedHashMap<String, BigDecimal>();
        var credits = new LinkedHashMap<String, BigDecimal>();
        debits.put(salariesAccount, sum(Payslip::getBasic));
        credits.put(netPayAccount, netTotal);
        payslips.stream().flatMap(p -> p.getLines().stream()).forEach(l -> {
            if (l.getExpenseAccountCode() != null) {
                debits.merge(l.getExpenseAccountCode(), l.getAmount(), BigDecimal::add);
            }
            if (l.getLiabilityAccountCode() != null) {
                credits.merge(l.getLiabilityAccountCode(), l.getAmount(), BigDecimal::add);
            }
        });
        return Stream.concat(debits.entrySet().stream().map(d -> new Booking(d.getKey(), d.getValue(), BigDecimal.ZERO)),
            credits.entrySet().stream().map(c -> new Booking(c.getKey(), BigDecimal.ZERO, c.getValue()))).filter(b -> b.debit().signum() != 0 || b.credit().signum() != 0).toList();
    }

    public boolean isPosted() { return journalId != null; }

    public boolean isReadyToPost() { return isApproved() && !isPosted(); }

    public void markPosted(UUID journal) {
        journalId = journal;
        postingError = null;
    }

    public void markPostingFailed(String reason) { postingError = reason.length() > POSTING_ERROR_MAX_LENGTH ? reason.substring(0, POSTING_ERROR_MAX_LENGTH) : reason; }

    public List<Payslip> getPayslips() { return payslips; }

    public String getNumber() { return number; }

    public LocalDate getPeriod() { return period; }

    public LocalDate getPayDate() { return payDate; }

    public UUID getDepartureId() { return departureId; }

    public BigDecimal getGrossTotal() { return grossTotal; }

    public BigDecimal getDeductionsTotal() { return deductionsTotal; }

    public BigDecimal getEmployerCostTotal() { return employerCostTotal; }

    public BigDecimal getNetTotal() { return netTotal; }

    public UUID getJournalId() { return journalId; }

    public String getPostingError() { return postingError; }
}
