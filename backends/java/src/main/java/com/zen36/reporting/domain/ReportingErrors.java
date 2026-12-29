package com.zen36.reporting.domain;

import com.zen36.sharedkernel.Error;
import java.util.Map;

/** Same codes and messages as ReportingErrors in .NET. */
public final class ReportingErrors {

    private ReportingErrors() { }

    public static final Error RUN_NOT_FOUND = Error.notFound("rpt.run_not_found", "Report run not found.");

    public static final Error NO_FILE = Error.notFound("rpt.run_no_file", "This run has no file (it failed).");

    public static final Error SCHEDULE_NOT_FOUND = Error.notFound("rpt.schedule_not_found", "Schedule not found.");

    public static Error reportNotFound(String code) { return Error.notFound("rpt.report_not_found", "Report '" + code + "' not found."); }

    public static Error notAllowed(String code) { return Error.forbidden("rpt.report_not_allowed", "You may not run report '" + code + "'."); }

    public static Error parameter(String name, String message) { return new Error("rpt.parameter_invalid", message, Error.Type.VALIDATION, Map.of(name, new String[] {message})); }

    public static Error formatUnknown(String format) { return Error.validation("rpt.format_unknown", "Output format '" + format + "' is not available."); }

    public static Error tooManyRows(int max) { return Error.rule("rpt.too_many_rows", "The report returned more than " + max + " rows; narrow the parameters."); }

    public static Error fileTooLarge(int max) { return Error.rule("rpt.file_too_large", "The output is larger than " + max + " bytes; narrow the parameters."); }

    public static Error badShape(String code) { return new Error("rpt.bad_dataset", "Report '" + code + "' returned rows that do not match its columns.", Error.Type.FAILURE); }

    static Error scheduleInvalid(String message) { return Error.validation("rpt.schedule_invalid", message); }
}
