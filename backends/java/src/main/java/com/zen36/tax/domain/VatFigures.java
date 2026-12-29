package com.zen36.tax.domain;


import java.math.BigDecimal;
import java.util.List;
import java.util.stream.IntStream;

/** What a return says. For other taxes than VAT only payable is used. */
public record VatFigures(BigDecimal taxableSales, BigDecimal zeroRatedSales, BigDecimal exemptSales, BigDecimal outputTax, BigDecimal taxablePurchases, BigDecimal inputTax,
                         BigDecimal withholdingCredits, BigDecimal creditBroughtForward, BigDecimal payable, BigDecimal creditCarriedForward) {

    public static VatFigures amount(BigDecimal payable) {
        var none = BigDecimal.ZERO;
        return new VatFigures(none, none, none, none, none, none, none, none, payable, none);
    }

    /** The same amounts, also when one has more zeros after the point. */
    public boolean same(VatFigures other) {
        var mine = all();
        var theirs = other.all();
        return IntStream.range(0, mine.size()).allMatch(i -> mine.get(i).compareTo(theirs.get(i)) == 0);
    }

    private List<BigDecimal> all() {
        return List.of(taxableSales, zeroRatedSales, exemptSales, outputTax, taxablePurchases, inputTax,
            withholdingCredits, creditBroughtForward, payable, creditCarriedForward);
    }
}
