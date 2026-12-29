package com.zen36.hr.application;

import com.zen36.hr.application.HrDtos.*;
import com.zen36.hr.domain.*;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.settings.Live;
import com.zen36.sharedkernel.PayrollTaxSource;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.function.BiConsumer;
import java.util.function.Function;
import java.util.stream.Collectors;
import java.util.stream.Stream;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * What approved payroll owes the authorities (PAYE, NSSF, SHIF, housing levy, NITA), and the yearly tax card (P9). Read from the frozen payslips; which tax a
 * line is for comes from its pay item. Pay counts in the month it is for, also when it was paid later.
 */
// Not yet: the authorities' own upload files, arrears on their own sheet, non-residents (no relief), benefits in kind.
@Service
@Transactional(readOnly = true)
public class PayrollReturnsService implements PayrollTaxSource {

    /** The codes the monthly obligations have in Tax. */
    private static final Map<String, PayrollTax> CODES = Map.of("PAYE", PayrollTax.IncomeTax, "NSSF", PayrollTax.Pension, "SHIF", PayrollTax.Health, "AHL", PayrollTax.HousingLevy, "NITA",
        PayrollTax.TrainingLevy);

    private final Store store;
    private final Live<HrOptions> options;

    PayrollReturnsService(Store store, Live<HrOptions> options) {
        this.store = store;
        this.options = options;
    }

    /** All five are due by the 9th of the next month. */
    private static LocalDate dueOn(LocalDate period) { return period.plusMonths(1).plusDays(8); }

    public PayrollReturnsDto month(int year, int month) {
        if (year < 2000 || year > 9000 || month < 1 || month > 12) {
            throw HrErrors.invalid("Choose a year and a month.").toException();
        }
        var period = LocalDate.of(year, month, 1);
        var taxes = new Taxes(HrSetupService.payItems(store));
        var employees = HrSetupService.employees(store).stream().collect(Collectors.toMap(Employee::getId, Function.identity()));
        var runs = runsOf(period);
        var counted = runs.stream().filter(PayrollRun::isApproved).toList();
        var lines = counted.stream().flatMap(r -> r.getPayslips().stream()).sorted(Comparator.comparing(Payslip::getEmployeeCode)).map(p -> line(p, employees.get(p.getEmployeeId()), taxes, period)).toList();
        var totals = List.of(
            total(PayrollTax.IncomeTax, lines, PayrollReturnLineDto::incomeTax, null), total(PayrollTax.Pension, lines, PayrollReturnLineDto::pensionEmployee, PayrollReturnLineDto::pensionEmployer),
            total(PayrollTax.Health, lines, PayrollReturnLineDto::health, null), total(PayrollTax.HousingLevy, lines, PayrollReturnLineDto::housingLevyEmployee, PayrollReturnLineDto::housingLevyEmployer),
            total(PayrollTax.TrainingLevy, lines, null, PayrollReturnLineDto::trainingLevy));
        return new PayrollReturnsDto(period, dueOn(period), counted.stream().map(PayrollRun::getNumber).toList(), totals, lines, problems(period, taxes, runs, lines));
    }

    private List<PayrollRun> runsOf(LocalDate period) {
        return store.list(PayrollRun.class, "select r from PayrollRun r where r.period = ?1 and r.status <> ?2 order by r.number", period, ApprovalStatus.Rejected);
    }

    private static PayrollReturnLineDto line(Payslip p, Employee e, Taxes taxes, LocalDate period) {
        var income = taxes.incomeTax(p, period);
        return new PayrollReturnLineDto(p.getEmployeeCode(), p.getEmployeeName(), TaxNumbersDto.of(e), p.getBasic(), p.getGross(), p.getTaxable(), income.charged(), income.relief(), income.tax(),
            taxes.deducted(p, PayrollTax.Pension), taxes.onTop(p, PayrollTax.Pension), taxes.deducted(p, PayrollTax.Health), taxes.deducted(p, PayrollTax.HousingLevy),
            taxes.onTop(p, PayrollTax.HousingLevy), taxes.onTop(p, PayrollTax.TrainingLevy));
    }

    /** employee, employer: null when that side pays nothing of it. */
    private static PayrollTaxTotalDto total(PayrollTax tax, List<PayrollReturnLineDto> lines, Function<PayrollReturnLineDto, BigDecimal> employee, Function<PayrollReturnLineDto, BigDecimal> employer) {
        var deducted = employee == null ? BigDecimal.ZERO : sum(lines.stream().map(employee));
        var onTop = employer == null ? BigDecimal.ZERO : sum(lines.stream().map(employer));
        return new PayrollTaxTotalDto(tax, deducted, onTop, deducted.add(onTop));
    }

    private static BigDecimal sum(Stream<BigDecimal> amounts) { return amounts.reduce(BigDecimal.ZERO, BigDecimal::add); }

    private List<PayrollReturnProblemDto> problems(LocalDate period, Taxes taxes, List<PayrollRun> runs, List<PayrollReturnLineDto> lines) {
        var found = new ArrayList<PayrollReturnProblemDto>();
        for (var run : runs) {
            if (!run.isApproved()) {
                found.add(new PayrollReturnProblemDto(PayrollReturnProblem.RunWaiting, run.getNumber()));
            } else if (run.getDepartureId() != null && run.getVerifiedAt() != null && options.get().dayOf(run.getVerifiedAt()).isAfter(dueOn(period))) {
                found.add(new PayrollReturnProblemDto(PayrollReturnProblem.ApprovedLate, run.getNumber()));
            }
        }
        Stream.of(PayrollTax.values()).filter(t -> !taxes.has(t)).forEach(t -> found.add(new PayrollReturnProblemDto(PayrollReturnProblem.TaxNotSetUp, t.name())));
        lines.forEach(l -> problemsOf(l, taxes).forEach(p -> found.add(new PayrollReturnProblemDto(p, l.employeeName()))));
        return found;
    }

    private static List<PayrollReturnProblem> problemsOf(PayrollReturnLineDto l, Taxes taxes) {
        var found = new ArrayList<PayrollReturnProblem>();
        BiConsumer<Boolean, PayrollReturnProblem> when = (is, problem) -> {
            if (is) {
                found.add(problem);
            }
        };
        var paid = l.gross().signum() > 0;
        when.accept(paid && l.pensionEmployee().signum() == 0 && taxes.has(PayrollTax.Pension), PayrollReturnProblem.WithoutPension);
        when.accept(paid && l.health().signum() == 0 && taxes.has(PayrollTax.Health), PayrollReturnProblem.WithoutHealth);
        when.accept(paid && l.housingLevyEmployee().signum() == 0 && taxes.has(PayrollTax.HousingLevy), PayrollReturnProblem.WithoutHousingLevy);
        when.accept(l.numbers().kraPin() == null, PayrollReturnProblem.NoKraPin);
        when.accept(l.numbers().idNumber() == null, PayrollReturnProblem.NoIdNumber);
        when.accept(l.numbers().nssfNumber() == null && l.pensionEmployee().signum() > 0, PayrollReturnProblem.NoNssfNumber);
        when.accept(l.numbers().shaNumber() == null && l.health().signum() > 0, PayrollReturnProblem.NoShaNumber);
        return found;
    }

    /** What they earned and what was deducted in each month of a year (P9). */
    public TaxCardDto taxCard(String code, int year) {
        var employee = HrSetupService.employee(store, code);
        var taxes = new Taxes(HrSetupService.payItems(store));
        var months = Payslips.of(store, employee.getId()).reversed().stream().filter(p -> p.getRun().isApproved() && p.getRun().getPeriod().getYear() == year).map(p -> {
            var income = taxes.incomeTax(p, p.getRun().getPeriod());
            return new TaxCardMonthDto(p.getRun().getPeriod(), p.getBasic(), p.getGross().subtract(p.getBasic()), p.getGross(), taxes.deducted(p, PayrollTax.Pension),
                taxes.deducted(p, PayrollTax.Health), taxes.deducted(p, PayrollTax.HousingLevy), taxes.otherBeforeTax(p), p.getTaxable(), income.charged(), income.relief(), income.tax());
        }).toList();
        return new TaxCardDto(employee.getCode(), employee.getName(), employee.getKraPin(), year, months);
    }

    /** Both shares. */
    @Override
    public BigDecimal owed(String code, int year, int month) {
        var tax = CODES.get(code);
        if (tax == null) {
            return null;
        }
        var taxes = new Taxes(HrSetupService.payItems(store));
        var slips = runsOf(LocalDate.of(year, month, 1)).stream().filter(PayrollRun::isApproved).flatMap(r -> r.getPayslips().stream()).toList();
        return slips.isEmpty() || !taxes.has(tax) ? null : sum(slips.stream().map(p -> taxes.deducted(p, tax).add(taxes.onTop(p, tax))));
    }

    /** The tax on the bands in force then, what the relief took off, and what was deducted. */
    private record IncomeTax(BigDecimal charged, BigDecimal relief, BigDecimal tax) { }

    /** Which line of a payslip is for which tax. */
    private static final class Taxes {

        private static final Set<PayrollTax> OWN_COLUMN = Set.of(PayrollTax.Pension, PayrollTax.Health, PayrollTax.HousingLevy);

        private final Map<String, PayItem> items;

        Taxes(List<PayItem> items) { this.items = items.stream().collect(Collectors.toMap(PayItem::getCode, Function.identity())); }

        boolean has(PayrollTax tax) { return items.values().stream().anyMatch(i -> i.getTax() == tax); }

        BigDecimal deducted(Payslip slip, PayrollTax tax) { return of(slip, tax, PayItemKind.Deduction); }

        /** What the employer pays. */
        BigDecimal onTop(Payslip slip, PayrollTax tax) { return of(slip, tax, PayItemKind.EmployerCost); }

        private BigDecimal of(Payslip slip, PayrollTax tax, PayItemKind kind) {
            return slip.sum(l -> l.getKind() == kind && items.containsKey(l.getPayItemCode()) && items.get(l.getPayItemCode()).getTax() == tax);
        }

        BigDecimal otherBeforeTax(Payslip slip) {
            return slip.sum(l -> {
                var item = items.get(l.getPayItemCode());
                return l.getKind() == PayItemKind.Deduction && item != null && item.isReducesTaxable() && (item.getTax() == null || !OWN_COLUMN.contains(item.getTax()));
            });
        }

        IncomeTax incomeTax(Payslip slip, LocalDate period) {
            var paid = deducted(slip, PayrollTax.IncomeTax);
            var end = period.plusMonths(1).minusDays(1);
            var onBands = sum(items.values().stream().filter(i -> i.getTax() == PayrollTax.IncomeTax).flatMap(i -> Stream.ofNullable(i.rateOn(end))).map(r -> r.onBands(slip.getTaxable())));
            var charged = paid.max(onBands.setScale(2, RoundingMode.HALF_UP));
            return new IncomeTax(charged, charged.subtract(paid), paid);
        }
    }
}
