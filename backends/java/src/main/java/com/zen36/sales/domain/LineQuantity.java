package com.zen36.sales.domain;

import java.math.BigDecimal;
import java.util.Comparator;
import java.util.List;

/** So much of an order line: delivered, invoiced or taken back. toStock: only for a return; false when it cannot be sold again. */
public record LineQuantity(int lineNo, BigDecimal quantity, boolean toStock) {

    public LineQuantity(int lineNo, BigDecimal quantity) { this(lineNo, quantity, false); }

    /** 1 to 200 lines, each order line at most once. */
    static List<LineQuantity> checked(List<LineQuantity> lines) {
        if (lines.isEmpty() || lines.size() > SalesOrder.MAX_LINES || lines.stream().map(LineQuantity::lineNo).distinct().count() != lines.size()) {
            throw SalesErrors.LINES_REQUIRED.toException();
        }
        return lines.stream().sorted(Comparator.comparingInt(LineQuantity::lineNo)).toList();
    }
}
