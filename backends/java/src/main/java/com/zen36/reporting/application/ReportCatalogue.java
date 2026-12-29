package com.zen36.reporting.application;

import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDataset;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.infrastructure.reports.ReportSource;
import com.zen36.infrastructure.settings.Live;
import com.zen36.reporting.domain.ReportingErrors;
import java.time.LocalDate;
import java.time.ZoneOffset;
import java.util.Comparator;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.function.Predicate;
import org.springframework.stereotype.Component;

/** The reports of every switched-on module, and running one of them. */
@Component
class ReportCatalogue {

    private record Entry(ReportDefinition report, ReportSource source) { }

    record Found(ReportArgs args, ReportDataset data) { }

    private final Map<String, Entry> reports = new TreeMap<>(String.CASE_INSENSITIVE_ORDER);
    private final Live<ReportingOptions> options;

    ReportCatalogue(List<ReportSource> sources, Live<ReportingOptions> options) {
        this.options = options;
        sources.forEach(s -> s.reports().forEach(r -> reports.put(r.code(), new Entry(r, s))));
    }

    /** Those that may be run. */
    List<ReportDefinition> list(Predicate<String> has) {
        return reports.values().stream().map(Entry::report).filter(r -> has.test(r.permission())).sorted(Comparator.comparing(ReportDefinition::module).thenComparing(ReportDefinition::name)).toList();
    }

    ReportDefinition find(String code, Predicate<String> has) {
        var entry = reports.get(code);
        if (entry == null) {
            throw ReportingErrors.reportNotFound(code).toException();
        }
        if (!has.test(entry.report().permission())) {
            throw ReportingErrors.notAllowed(entry.report().code()).toException();
        }
        return entry.report();
    }

    static ReportArgs args(ReportDefinition report, Map<String, String> given) { return ReportParameters.resolve(report, given, LocalDate.now(ZoneOffset.UTC)); }

    Found run(ReportDefinition report, Map<String, String> given) {
        var args = args(report, given);
        var data = reports.get(report.code()).source().run(report.code(), args);
        var max = options.get().maxRows();
        if (data.rows().size() > max) {
            throw ReportingErrors.tooManyRows(max).toException();
        }
        var width = report.columns().size();
        if (data.rows().stream().anyMatch(r -> r.size() != width) || data.totals() != null && data.totals().size() != width) {
            throw ReportingErrors.badShape(report.code()).toException();
        }
        return new Found(args, data);
    }
}
