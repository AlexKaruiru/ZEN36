package com.zen36.education.domain;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.ArrayList;
import java.util.List;

/** Takes bursaries off fees: the percentages off every line, then what is left of the amounts off the lines in order. */
public final class FeeCalculator {

    private FeeCalculator() { }

    /** charged: after bursaries. */
    public record Line(String description, String incomeAccountCode, BigDecimal amount, BigDecimal charged) { }

    /** fixedDiscount: the part of the discount that came from amounts. */
    public record Fees(List<Line> lines, BigDecimal discount, BigDecimal fixedDiscount) { }

    /** fixedLeft: the amounts of the term's bursaries that earlier invoices did not use. */
    public static Fees apply(List<FeeLine> owed, BigDecimal percent, BigDecimal fixedLeft) {
        var rate = percent.min(GradingScale.HUNDRED).movePointLeft(2);
        var left = fixedLeft.max(BigDecimal.ZERO);
        var discount = BigDecimal.ZERO;
        var fixed = BigDecimal.ZERO;
        var lines = new ArrayList<Line>();
        for (var l : owed) {
            var charged = l.getAmount().subtract(l.getAmount().multiply(rate).setScale(2, RoundingMode.HALF_UP));
            var off = charged.min(left.subtract(fixed));
            charged = charged.subtract(off);
            fixed = fixed.add(off);
            discount = discount.add(l.getAmount()).subtract(charged);
            lines.add(new Line(l.getDescription(), l.getIncomeAccountCode(), l.getAmount(), charged));
        }
        return new Fees(List.copyOf(lines), discount, fixed);
    }
}
