package com.zen36.desk.domain;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.sharedkernel.Error;
import java.util.Locale;

/** Same codes and messages as DeskErrors in .NET. */
public final class DeskErrors {

    private DeskErrors() { }

    public static final Error BUSY = Error.conflict("desk.busy", "Someone else changed this just now. Look at it again.");

    public static final Error NO_WORKING_HOURS = Error.rule("desk.no_working_hours", "No working hours are set up, so nothing can be due.");

    public static Error invalid(String message) { return Error.validation("desk.invalid", message); }

    public static Error notFound(String what) { return Error.notFound("desk.not_found", what + " was not found."); }

    public static Error exists(String what) { return Error.conflict("desk.exists", what + " already exists."); }

    public static Error notAllowed(String message) { return Error.forbidden("desk.not_allowed", message); }

    public static Error status(String number, TicketStatus status) { return Error.rule("desk.status", "Ticket " + number + " is " + status + ": that is not possible now."); }

    static boolean unfitText(String value, int max) { return value == null || value.isBlank() || value.strip().length() > max; }

    /** User names are kept as the core has them. */
    static String user(String value) { return clean(value) == null ? null : clean(value).toLowerCase(Locale.ROOT); }
}
