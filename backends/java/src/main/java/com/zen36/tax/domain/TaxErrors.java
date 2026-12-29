package com.zen36.tax.domain;


import com.zen36.sharedkernel.Checks;
import com.zen36.sharedkernel.Error;
import java.math.BigDecimal;

/** Same codes and messages as TaxErrors in .NET, with the checks they go with. */
public final class TaxErrors {

    public static final Error ETIMS_OFF = Error.rule("tax.etims_off", "eTIMS sending is off (Tax:Etims:Mode). Set it to Simulate for testing; live OSCU/VSCU is not built yet.");

    private TaxErrors() { }

    public static Error invalid(String message) { return Error.validation("tax.invalid", message); }

    public static Error notFound(String what, String key) { return Error.notFound("tax.not_found", what + " '" + key + "' was not found."); }

    public static Error exists(String what, String key) { return Error.conflict("tax.exists", what + " '" + key + "' already exists."); }

    public static Error returnFiled(String code, String period) { return Error.rule("tax.return_filed", "The " + code + " return for " + period + " is filed: nothing that counts in it can change."); }

    public static Error returnNotFiled(String code, String period) { return Error.rule("tax.return_not_filed", "The " + code + " return for " + period + " is not filed yet."); }

    public static Error periodOpen(String period) { return Error.rule("tax.period_open", period + " has not ended: prepare its return after the month end."); }

    public static Error figuresChanged(String code, String period) {
        return Error.rule("tax.figures_changed", "The figures of the " + code + " return for " + period + " changed after it was prepared: prepare it again before filing.");
    }

    /** 1 to max letters, digits, '-', '/' or '_', in any case. */
    static boolean badCode(String value, int max) {
        var code = Checks.code(value);
        return code.isEmpty() || code.length() > max || !code.matches("[A-Z0-9/_-]+");
    }

    /** 0 or more, 2 decimals. */
    public static boolean money(BigDecimal value) { return value != null && value.signum() >= 0 && Checks.fits(value, 2); }
}
