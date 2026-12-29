package com.zen36.reporting.application;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.infrastructure.reports.ReportArgs;
import com.zen36.infrastructure.reports.ReportDefinition.ParameterType;
import com.zen36.infrastructure.reports.ReportDefinition;
import com.zen36.reporting.domain.ReportingErrors;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.YearMonth;
import java.time.format.DateTimeParseException;
import java.util.LinkedHashMap;
import java.util.Locale;
import java.util.Map;
import java.util.TreeMap;
import java.util.regex.Pattern;

/**
 * Checks and converts what was typed for a report's parameters. A date is yyyy-MM-dd or a word that moves with the calendar, handy for schedules: @today, @yesterday,
 * @monthStart, @monthEnd, @prevMonthStart, @prevMonthEnd, @yearStart, @prevYearEnd. A number may be @year and @month (this month), @prevMonthYear and @prevMonth
 * (the month before) or @prevYear.
 */
final class ReportParameters {

    private static final int LONGEST = 200;
    private static final Pattern DATE = Pattern.compile("\\d{4}-\\d{2}-\\d{2}");
    private static final Pattern NUMBER = Pattern.compile("[+-]?(\\d[\\d,]*(\\.\\d*)?|\\.\\d+)");

    private ReportParameters() { }

    static ReportArgs resolve(ReportDefinition report, Map<String, String> given, LocalDate today) {
        var typed = new TreeMap<String, String>(String.CASE_INSENSITIVE_ORDER);
        typed.putAll(given);
        var unknown = given.keySet().stream().filter(k -> report.parameters().stream().noneMatch(p -> p.name().equalsIgnoreCase(k))).findFirst();
        if (unknown.isPresent()) {
            throw ReportingErrors.parameter(unknown.get(), "Report '" + report.code() + "' has no parameter '" + unknown.get() + "'.").toException();
        }
        var values = new LinkedHashMap<String, Object>();
        for (var p : report.parameters()) {
            var text = clean(typed.get(p.name()));
            if (text == null && p.required()) {
                throw ReportingErrors.parameter(p.name(), p.label() + " is required.").toException();
            }
            var value = text == null ? null : converted(p.type(), text, today);
            if (text != null && value == null) {
                throw ReportingErrors.parameter(p.name(), p.label() + " is not a valid " + p.type().name().toLowerCase(Locale.ROOT) + ".").toException();
            }
            values.put(p.name(), value);
        }
        return new ReportArgs(values);
    }

    /** Null when it is not one. */
    private static Object converted(ParameterType type, String text, LocalDate today) {
        return switch (type) {
            case Date -> date(text, today);
            case Number -> number(text, today);
            case Boolean -> "true".equalsIgnoreCase(text) ? Boolean.TRUE : "false".equalsIgnoreCase(text) ? Boolean.FALSE : null;
            case Text -> text.length() <= LONGEST ? text : null;
        };
    }

    private static BigDecimal number(String text, LocalDate today) {
        var before = today.minusMonths(1);
        return switch (text.toLowerCase(Locale.ROOT)) {
            case "@year" -> BigDecimal.valueOf(today.getYear());
            case "@month" -> BigDecimal.valueOf(today.getMonthValue());
            case "@prevmonthyear" -> BigDecimal.valueOf(before.getYear());
            case "@prevmonth" -> BigDecimal.valueOf(before.getMonthValue());
            case "@prevyear" -> BigDecimal.valueOf(today.getYear() - 1L);
            default -> NUMBER.matcher(text).matches() ? new BigDecimal(text.replace(",", "")) : null;
        };
    }

    private static LocalDate date(String text, LocalDate today) {
        var month = YearMonth.from(today);
        return switch (text.toLowerCase(Locale.ROOT)) {
            case "@today" -> today;
            case "@yesterday" -> today.minusDays(1);
            case "@monthstart" -> month.atDay(1);
            case "@monthend" -> month.atEndOfMonth();
            case "@prevmonthstart" -> month.minusMonths(1).atDay(1);
            case "@prevmonthend" -> month.minusMonths(1).atEndOfMonth();
            case "@yearstart" -> LocalDate.of(today.getYear(), 1, 1);
            case "@prevyearend" -> LocalDate.of(today.getYear() - 1, 12, 31);
            default -> day(text);
        };
    }

    private static LocalDate day(String text) {
        try {
            return DATE.matcher(text).matches() ? LocalDate.parse(text) : null;
        } catch (DateTimeParseException e) {
            return null; // such as 31 February
        }
    }
}
