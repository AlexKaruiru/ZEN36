package com.zen36.reporting.application;

import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition.ColumnType;
import com.zen36.infrastructure.reports.ReportDefinition.ReportColumn;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.nio.charset.StandardCharsets;
import java.text.DecimalFormat;
import java.text.DecimalFormatSymbols;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.List;
import java.util.Locale;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;
import org.springframework.web.util.HtmlUtils;

/** A page to print; the browser makes a PDF of it. Every text in it is escaped. */
@Component
class HtmlReports implements ReportEngine {

    private static final DateTimeFormatter DAY = DateTimeFormatter.ofPattern("dd MMM yyyy", Locale.ENGLISH);
    private static final String STYLE = "body{font-family:system-ui,sans-serif;font-size:12px;margin:24px}thead{display:table-header-group}tr{break-inside:avoid}"
        + "table{border-collapse:collapse;width:100%}th,td{border-bottom:1px solid #ddd;padding:4px 6px;text-align:left}td.n,th.n{text-align:right;font-variant-numeric:tabular-nums}"
        + "tfoot td{font-weight:600;border-top:2px solid #333}.meta{color:#555}";

    @Override
    public String format() { return "html"; }

    @Override
    public String contentType() { return "text/html; charset=utf-8"; }

    @Override
    public byte[] render(Sheet sheet) {
        var columns = sheet.report().columns();
        var name = escaped(sheet.report().name());
        var given = sheet.labels().entrySet().stream().filter(p -> !p.getValue().isEmpty()).map(p -> p.getKey() + ": " + p.getValue()).collect(Collectors.joining(", "));
        var page = new StringBuilder("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>").append(name).append("</title><style>").append(STYLE).append("</style></head><body><h1>").append(name)
            .append("</h1><p class=\"meta\">").append(escaped(given)).append("<br>Generated ").append(MINUTES.format(sheet.madeAt())).append(" UTC by ").append(escaped(sheet.madeBy()))
            .append("</p><table><thead>");
        row(page, "th", columns, columns.stream().map(ReportColumn::label).toList());
        page.append("</thead><tbody>");
        sheet.data().rows().forEach(r -> row(page, "td", columns, r));
        page.append("</tbody>");
        if (sheet.data().totals() != null) {
            page.append("<tfoot>");
            row(page, "td", columns, sheet.data().totals());
            page.append("</tfoot>");
        }
        page.append("</table>");
        sheet.data().notes().forEach(n -> page.append("<p class=\"meta\">").append(escaped(n)).append("</p>"));
        return page.append("</body></html>").toString().getBytes(StandardCharsets.UTF_8);
    }

    private static void row(StringBuilder page, String cell, List<ReportColumn> columns, List<?> values) {
        page.append("<tr>");
        for (var i = 0; i < columns.size(); i++) {
            var type = columns.get(i).type();
            page.append('<').append(cell).append(type == ColumnType.Money || type == ColumnType.Number ? " class=\"n\">" : ">").append(escaped(readable(values.get(i), type))).append("</").append(cell)
                .append('>');
        }
        page.append("</tr>");
    }

    private static String escaped(String text) { return HtmlUtils.htmlEscape(text, "UTF-8"); }

    /** For people: 7,500.00 and 01 Dec 2026. */
    private static String readable(Object value, ColumnType type) {
        return switch (value) {
            case BigDecimal amount when type == ColumnType.Money -> ReportDataset.money(amount);
            case BigDecimal number -> number(number);
            case LocalDate day -> DAY.format(day);
            case null, default -> ReportEngine.text(value);
        };
    }

    private static String number(BigDecimal number) {
        var format = new DecimalFormat("#,##0.####", DecimalFormatSymbols.getInstance(Locale.ROOT));
        format.setRoundingMode(RoundingMode.HALF_UP);
        return format.format(number);
    }
}
