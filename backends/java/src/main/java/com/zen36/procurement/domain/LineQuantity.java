package com.zen36.procurement.domain;

import java.math.BigDecimal;
import java.util.Comparator;
import java.util.List;

/** So much of an order line: received, invoiced or sent back. unitPrice: only for an invoice. */
public record LineQuantity(int lineNo, BigDecimal quantity, BigDecimal unitPrice) {

    public LineQuantity(int lineNo, BigDecimal quantity) { this(lineNo, quantity, null); }

    /** 1 to 200 lines, each order line at most once. */
    static List<LineQuantity> checked(List<LineQuantity> lines) {
        if (lines.isEmpty() || lines.size() > PurchaseOrder.MAX_LINES || lines.stream().map(LineQuantity::lineNo).distinct().count() != lines.size()) {
            throw ProcErrors.LINES_REQUIRED.toException();
        }
        return lines.stream().sorted(Comparator.comparingInt(LineQuantity::lineNo)).toList();
    }
}
