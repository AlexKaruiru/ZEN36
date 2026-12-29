package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.orZero;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.HashMap;
import java.util.List;

/**
 * One employee's month, in this order: basic, then earnings (fixed or % of basic) = gross, items on Basic/Gross (deductions before tax lower taxable
 * pay), items on Taxable (e.g. income tax bands less relief) = net. Within a step, items go by sequence then code. Amounts are rounded per item.
 */
// Days not paid (joined or left during the month, unpaid leave, absence) lower the basic salary first; see PayDays.
// Not yet: arrears, loans with balances, overtime from attendance, multi-currency pay.
public final class PayrollCalculator {

    /** limitCharges: charges stop at what may be deducted in all; the other deductions are never cut. */
    public record Rounding(int decimals, boolean limitCharges) { }

    private static final Comparator<PayItem> ORDER = Comparator.<PayItem, Boolean>comparing(i -> i.getKind() != PayItemKind.Earning).thenComparing(PayItem::getBasis)
        .thenComparing(PayItem::getSequence).thenComparing(PayItem::getCode);

    private final List<PayItem> items;
    private final LocalDate asOf;
    private final Rounding rounding;
    private final List<PayCharge> charges;

    public PayrollCalculator(List<PayItem> items, LocalDate asOf, Rounding rounding, List<PayCharge> charges) {
        this.items = items.stream().filter(PayItem::isActive).sorted(ORDER).toList();
        this.asOf = asOf;
        this.rounding = rounding;
        this.charges = charges;
    }

    public Payslip payslip(PayrollRun run, Employee employee, PayDays days) {
        var assigned = new HashMap<String, BigDecimal>();
        employee.getPayItems().forEach(a -> assigned.put(a.getPayItemCode(), a.getAmount()));
        var basic = days.due(employee.getBasicSalary(), rounding.decimals());
        var gross = basic;
        var taxable = basic;
        var lines = new ArrayList<PayslipLine>();
        for (var item : items) {
            if (!item.isAppliesToAll() && !assigned.containsKey(item.getCode())) {
                continue;
            }
            var basis = switch (item.getBasis()) {
                case Basic -> basic;
                case Gross -> gross;
                case Taxable -> taxable.max(BigDecimal.ZERO);
            };
            var amount = amount(item, assigned.get(item.getCode()), basis);
            var due = item.isByDaysPaid() ? days.due(amount, rounding.decimals()) : amount;
            if (due.signum() == 0) {
                continue;
            }
            lines.add(new PayslipLine(item, due));
            if (item.getKind() == PayItemKind.Earning) {
                gross = gross.add(due);
                taxable = item.isTaxable() ? taxable.add(due) : taxable;
            } else if (item.isReducesTaxable()) {
                taxable = taxable.subtract(due);
            }
        }
        takeCharges(lines, gross);
        // Shown as earnings, then deductions, then employer costs (the order of working out within each).
        var slip = new Payslip(run, employee, basic, lines.stream().sorted(Comparator.comparing(PayslipLine::getKind)).toList(), taxable.max(BigDecimal.ZERO), days);
        if (slip.getNet().signum() < 0) {
            throw HrErrors.negativeNet(employee.getCode()).toException();
        }
        return slip;
    }

    /** Last, and never more than there is. */
    private void takeCharges(List<PayslipLine> lines, BigDecimal gross) {
        var left = rounding.limitCharges() ? mostToDeduct(gross) : gross;
        for (var line : lines) {
            left = line.getKind() == PayItemKind.Deduction ? left.subtract(line.getAmount()) : left;
        }
        for (var charge : charges) {
            var taken = left.min(charge.amount());
            if (taken.signum() > 0) {
                lines.add(new PayslipLine(charge, taken));
                left = left.subtract(taken);
            }
        }
    }

    /** All deductions together may take at most two thirds of the wages (Kenya, Employment Act 2007 s. 19(3)). */
    private BigDecimal mostToDeduct(BigDecimal gross) { return gross.multiply(BigDecimal.TWO).divide(BigDecimal.valueOf(3), rounding.decimals(), RoundingMode.DOWN); }

    private BigDecimal amount(PayItem item, BigDecimal fixedAmount, BigDecimal basis) {
        if (item.getMethod() == PayMethod.Fixed) {
            return orZero(fixedAmount);
        }
        var rate = item.rateOn(asOf);
        if (rate == null) {
            throw HrErrors.noRate(item.getCode(), asOf).toException();
        }
        var raw = switch (item.getMethod()) {
            case Flat -> basis.signum() > 0 ? rate.getAmount() : BigDecimal.ZERO;
            case Percent -> {
                var share = basis.multiply(rate.getRate()).movePointLeft(2);
                yield rate.getMinimum() == null ? share : basis.min(share.max(rate.getMinimum())); // nothing on nothing, and never more than the pay
            }
            default -> rate.onBands(basis).subtract(orZero(rate.getRelief())).max(BigDecimal.ZERO);
        };
        return (rate.getCap() == null ? raw : raw.min(rate.getCap())).setScale(rounding.decimals(), RoundingMode.HALF_UP);
    }
}
