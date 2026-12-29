package com.zen36.reporting.application;

import com.zen36.infrastructure.reports.ReportDefinition.ReportColumn;
import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.stream.Collectors;
import org.springframework.stereotype.Component;

/** CSV as in RFC 4180, UTF-8 with a mark at the start so that Excel opens it right. Text that starts like a formula gets a ' in front. */
@Component
class CsvReports implements ReportEngine {

    private static final char MARK = '\uFEFF';

    @Override
    public String format() { return "csv"; }

    @Override
    public String contentType() { return "text/csv; charset=utf-8"; }

    @Override
    public byte[] render(Sheet sheet) {
        var text = new StringBuilder().append(MARK);
        line(text, sheet.report().columns().stream().map(ReportColumn::label).toList());
        sheet.data().rows().forEach(r -> line(text, r));
        if (sheet.data().totals() != null) {
            line(text, sheet.data().totals());
        }
        return text.toString().getBytes(StandardCharsets.UTF_8);
    }

    private static void line(StringBuilder text, List<?> values) { text.append(values.stream().map(CsvReports::field).collect(Collectors.joining(","))).append("\r\n"); }

    private static String field(Object value) {
        var text = ReportEngine.text(value);
        if (value instanceof String && !text.isEmpty() && "=+-@\t\r".indexOf(text.charAt(0)) >= 0) {
            text = "'" + text;
        }
        return text.chars().anyMatch(c -> ",\"\r\n".indexOf(c) >= 0) ? '"' + text.replace("\"", "\"\"") + '"' : text;
    }
}
