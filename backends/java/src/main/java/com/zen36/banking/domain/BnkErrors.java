package com.zen36.banking.domain;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.sharedkernel.Error;
import java.util.Collection;
import java.util.TreeSet;
import java.util.regex.Pattern;

/** Same codes and messages as BnkErrors in .NET. */
public final class BnkErrors {

    private static final Pattern CODE = Pattern.compile("[A-Z0-9/_.-]+");
    private static final int MOST_ROLES = 20;

    private BnkErrors() { }

    public static Error invalid(String message) { return Error.validation("bnk.invalid", message); }

    public static Error notFound(String what, String key) { return Error.notFound("bnk.not_found", what + " '" + key + "' was not found."); }

    public static Error exists(String what, String key) { return Error.conflict("bnk.exists", what + " '" + key + "' already exists."); }

    public static Error rule(String code, String message) { return Error.rule("bnk." + code, message); }

    public static final Error GATEWAY_OFF = Error.rule("bnk.gateway_off", "The core banking link is off: set Banking:Gateway:Mode (Simulate until an adapter is installed).");

    public static final Error BUSY = Error.conflict("bnk.busy", "Someone else raised a request at the same moment. Try again.");

    private static boolean unfitCode(String code, int max) { return code.length() > max || !CODE.matcher(code).matches(); }

    /** In capitals. */
    static String codeOf(String value, int max, String what) {
        var code = code(value);
        if (unfitCode(code, max)) {
            throw invalid(what + ": 1 to " + max + " letters, digits, '-', '/', '_' or '.'.").toException();
        }
        return code;
    }

    /** Role codes in capitals, each once and sorted, joined with commas (so two role sets compare as text). */
    public static String roles(Collection<String> roles) {
        var list = new TreeSet<String>();
        if (roles != null) {
            roles.forEach(r -> list.add(codeOf(r, 30, "Core role")));
        }
        if (list.isEmpty() || list.size() > MOST_ROLES) {
            throw invalid("1 to 20 core banking roles are required.").toException();
        }
        return String.join(",", list);
    }
}
