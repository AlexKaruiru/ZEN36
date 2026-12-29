package com.zen36.reporting.application;

import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition;
import java.math.BigDecimal;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.Locale;
import java.util.Map;

/** Lays out what a report found as a file. The modules that declare reports never see one. */
interface ReportEngine {

    /** labels: the parameters that were given, by their label. */
    record Sheet(ReportDefinition report, ReportDataset data, Map<String, String> labels, OffsetDateTime madeAt, String madeBy) { }

    /** Also the end of the file name. */
    String format();

    String contentType();

    byte[] render(Sheet sheet);

    /** Always the same text for the same value, for files that other programs read. */
    static String text(Object value) {
        return switch (value) {
            case null -> "";
            case BigDecimal amount -> amount.toPlainString();
            case OffsetDateTime at -> MINUTES.format(at.withOffsetSameInstant(ZoneOffset.UTC));
            default -> value.toString();
        };
    }

    DateTimeFormatter MINUTES = DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm", Locale.ROOT);
}
