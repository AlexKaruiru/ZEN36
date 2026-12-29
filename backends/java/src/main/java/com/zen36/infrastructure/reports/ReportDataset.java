package com.zen36.infrastructure.reports;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.text.DecimalFormat;
import java.text.DecimalFormatSymbols;
import java.util.Arrays;
import java.util.List;
import java.util.Locale;
import java.util.stream.Stream;

/**
 * What a report found: one value per column in every row, in the order of the columns.
 *
 * @param totals a row as well; null without one
 */
public record ReportDataset(List<List<Object>> rows, List<Object> totals, List<String> notes) {

    public static ReportDataset of(Stream<List<Object>> rows) { return new ReportDataset(rows.toList(), null, List.of()); }

    public ReportDataset withTotals(Object... values) { return new ReportDataset(rows, row(values), notes); }

    public ReportDataset withNotes(String... texts) { return new ReportDataset(rows, totals, List.of(texts)); }

    /** Values may be null. */
    public static List<Object> row(Object... values) { return Arrays.asList(values); }

    /** All amounts of a column added up. */
    public BigDecimal sum(int column) { return rows.stream().map(r -> (BigDecimal) r.get(column)).reduce(BigDecimal.ZERO, BigDecimal::add); }

    /** For people: 7,500.00. */
    public static String money(BigDecimal amount) {
        var format = new DecimalFormat("#,##0.00##", DecimalFormatSymbols.getInstance(Locale.ROOT));
        format.setRoundingMode(RoundingMode.HALF_UP);
        return format.format(amount);
    }
}
