package com.zen36.tax.domain;


import java.math.BigDecimal;
import java.util.List;
import java.util.Set;

/** VAT return maths: sales split standard / zero-rated / exempt by tax code; payable never negative (the rest carries forward). */
public final class VatCalculator {

    private VatCalculator() { }

    public record Line(boolean sale, String taxCode, BigDecimal rate, BigDecimal net, BigDecimal tax) { }

    /** exemptCodes in capitals. */
    public static VatFigures compute(List<Line> lines, Set<String> exemptCodes, BigDecimal withholdingCredits, BigDecimal creditBroughtForward) {
        BigDecimal taxable = BigDecimal.ZERO, zero = BigDecimal.ZERO, exempt = BigDecimal.ZERO, output = BigDecimal.ZERO, purchases = BigDecimal.ZERO, input = BigDecimal.ZERO;
        for (var l : lines) {
            var rated = l.rate().signum() > 0;
            if (l.taxCode() == null) {
                continue;
            }
            if (!l.sale()) {
                purchases = rated ? purchases.add(l.net()) : purchases;
                input = input.add(l.tax());
            } else if (rated) {
                taxable = taxable.add(l.net());
                output = output.add(l.tax());
            } else if (exemptCodes.contains(l.taxCode())) {
                exempt = exempt.add(l.net());
            } else {
                zero = zero.add(l.net());
            }
        }
        var due = output.subtract(input).subtract(withholdingCredits).subtract(creditBroughtForward);
        return new VatFigures(taxable, zero, exempt, output, purchases, input, withholdingCredits, creditBroughtForward, due.max(BigDecimal.ZERO), due.negate().max(BigDecimal.ZERO));
    }
}
