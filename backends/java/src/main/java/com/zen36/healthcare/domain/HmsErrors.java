package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.fits;

import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.regex.Pattern;

/** Same codes and messages as HmsErrors in .NET. */
public final class HmsErrors {

    private static final Pattern CODE = Pattern.compile("[A-Z0-9/_.-]+");

    private HmsErrors() { }

    public static final Error BILLING_NOT_CONFIGURED = Error.rule("hms.billing_not_configured", "Set Healthcare:CurrencyCode and Healthcare:ReceivableAccountCode before billing.");

    public static Error invalid(String message) { return Error.validation("hms.invalid", message); }

    public static Error notFound(String what, String key) { return Error.notFound("hms.not_found", what + " '" + key + "' was not found."); }

    public static Error exists(String what, String key) { return Error.conflict("hms.exists", what + " '" + key + "' already exists."); }

    public static Error visitClosed(String visitNo) { return Error.rule("hms.visit_closed", "Visit " + visitNo + " is closed."); }

    public static Error rule(String code, String message) { return Error.rule("hms." + code, message); }

    static Error samePerson() { return Error.forbidden("hms.same_person", "The result must be verified by someone other than who entered it."); }

    static boolean unfitCode(String code, int max) { return code.length() > max || !CODE.matcher(code).matches(); }

    static boolean unfitMoney(BigDecimal value) { return value.signum() < 0 || !fits(value, 2); }

    static BigDecimal cents(BigDecimal value) { return value.setScale(2, RoundingMode.HALF_UP); }
}
