package com.zen36.inventory.domain;


import com.zen36.sharedkernel.Checks;
import java.util.regex.Pattern;

final class Codes {

    private static final Pattern FORM = Pattern.compile("[A-Z0-9][A-Z0-9._-]{0,29}");

    private Codes() { }

    static String checked(String code) {
        var normalized = Checks.code(code);
        if (!FORM.matcher(normalized).matches()) {
            throw InvErrors.CODE_INVALID.toException();
        }
        return normalized;
    }
}
