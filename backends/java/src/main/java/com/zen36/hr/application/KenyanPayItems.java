package com.zen36.hr.application;

import com.zen36.hr.application.HrDtos.AddKenyanItemsRequest;
import com.zen36.hr.domain.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;

/**
 * The items every payroll in Kenya has. Rates as published: PAYE bands and relief (KRA PAYE guide, from July 2023), NSSF year 4 (NSSF notice to employers,
 * 6% of up to 108,000), SHIF 2.75% but at least 300 (SHA), housing levy 1.5% each (KRA), NITA 50 a head (KRA). Pension, health and levy lower the taxable
 * pay since December 2024. These only start an item: a change in the law is a new rate from its date.
 */
// Not yet: NSSF before February 2026 (another limit each year), private pension on top of NSSF (tax free up to 30,000 together), declared reliefs.
final class KenyanPayItems {

    private KenyanPayItems() { }

    private record Usual(String code, String name, PayItem.Rule rule, int order, String account, PayrollTax tax, LocalDate from, PayItemRate.Terms terms) { }

    /** Those for which there is no item of that kind and tax yet. */
    static List<PayItem> missing(AddKenyanItemsRequest accounts, List<PayItem> have) {
        var made = new ArrayList<PayItem>();
        for (var u : usual(accounts)) {
            if (have.stream().anyMatch(h -> h.getTax() == u.tax() && h.getKind() == u.rule().kind())) {
                continue;
            }
            if (have.stream().anyMatch(h -> h.getCode().equals(u.code()))) {
                throw HrErrors.payItemNotMarked(u.code()).toException();
            }
            var item = PayItem.create(u.code(), u.name(), u.rule(), u.order(), u.rule().kind() == PayItemKind.EmployerCost ? accounts.expenseAccountCode() : null, u.account(), false, u.tax());
            item.addRate(u.from(), u.terms());
            made.add(item);
        }
        return made;
    }

    private static List<Usual> usual(AddKenyanItemsRequest a) {
        var february2026 = LocalDate.of(2026, 2, 1);
        var levySince = LocalDate.of(2024, 3, 19);
        var beforeTax = rule(PayItemKind.Deduction, PayMethod.Percent, PayBasis.Gross, true);
        var employer = rule(PayItemKind.EmployerCost, PayMethod.Percent, PayBasis.Gross, false);
        return List.of(
            new Usual("NSSF", "NSSF", beforeTax, 1, a.pensionAccountCode(), PayrollTax.Pension, february2026, percent("6", "6480", null)),
            new Usual("SHIF", "Health insurance (SHIF)", beforeTax, 2, a.healthAccountCode(), PayrollTax.Health, LocalDate.of(2024, 10, 1), percent("2.75", null, "300")),
            new Usual("AHL", "Housing levy", beforeTax, 3, a.housingLevyAccountCode(), PayrollTax.HousingLevy, levySince, percent("1.5", null, null)),
            new Usual("PAYE", "Income tax (PAYE)", rule(PayItemKind.Deduction, PayMethod.Bands, PayBasis.Taxable, false), 1, a.incomeTaxAccountCode(), PayrollTax.IncomeTax,
                LocalDate.of(2023, 7, 1), new PayItemRate.Terms(null, null, new BigDecimal("2400"),
                    List.of(band("0", "10"), band("24000", "25"), band("32333", "30"), band("500000", "32.5"), band("800000", "35")), null, null)),
            new Usual("NSSF-ER", "NSSF (employer)", employer, 1, a.pensionAccountCode(), PayrollTax.Pension, february2026, percent("6", "6480", null)),
            new Usual("AHL-ER", "Housing levy (employer)", employer, 2, a.housingLevyAccountCode(), PayrollTax.HousingLevy, levySince, percent("1.5", null, null)),
            new Usual("NITA", "Training levy (NITA)", rule(PayItemKind.EmployerCost, PayMethod.Flat, PayBasis.Gross, false), 3, a.trainingLevyAccountCode(), PayrollTax.TrainingLevy,
                LocalDate.of(2024, 1, 1), new PayItemRate.Terms(null, null, null, List.of(), null, new BigDecimal("50"))));
    }

    /** All of them apply to everybody. */
    private static PayItem.Rule rule(PayItemKind kind, PayMethod method, PayBasis basis, boolean beforeTax) { return new PayItem.Rule(kind, method, basis, false, beforeTax, true); }

    private static PayItemRate.Terms percent(String rate, String cap, String minimum) {
        return new PayItemRate.Terms(new BigDecimal(rate), cap == null ? null : new BigDecimal(cap), null, List.of(), minimum == null ? null : new BigDecimal(minimum), null);
    }

    private static PayItemRate.Band band(String from, String rate) { return new PayItemRate.Band(new BigDecimal(from), new BigDecimal(rate)); }
}
