package com.zen36.projects.domain;

import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.util.regex.Pattern;

/** Same codes and messages as PrjErrors in .NET. */
public final class PrjErrors {

    private static final Pattern CODE = Pattern.compile("[A-Z0-9/_.-]+");

    private PrjErrors() { }

    public static Error invalid(String message) { return Error.validation("prj.invalid", message); }

    public static Error notFound(String what, String key) { return Error.notFound("prj.not_found", what + " '" + key + "' was not found."); }

    public static Error exists(String what, String key) { return Error.conflict("prj.exists", what + " '" + key + "' already exists."); }

    public static Error rule(String code, String message) { return Error.rule("prj." + code, message); }

    public static Error notActive(String code) { return rule("not_active", "Project " + code + " is not active."); }

    public static Error notAllowed(String message) { return Error.forbidden("prj.not_allowed", message); }

    /** In capitals, at most 20 characters. */
    static String codeOf(String value, String what) {
        var code = code(value);
        if (code.length() > 20 || !CODE.matcher(code).matches()) {
            throw invalid(what + ": 1 to 20 letters, digits, '-', '/', '_' or '.'.").toException();
        }
        return code;
    }

    static boolean unfitMoney(BigDecimal value) { return value.signum() < 0 || !fits(value, 2); }
}
