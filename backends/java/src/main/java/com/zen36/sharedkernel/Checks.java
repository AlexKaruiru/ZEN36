package com.zen36.sharedkernel;

import java.math.BigDecimal;
import java.time.LocalDate;

/** Small checks that every module's domain needs. */
public final class Checks {

    private Checks() { }

    /** Trimmed; null when there is nothing in it. */
    public static String clean(String value) { return value == null || value.isBlank() ? null : value.trim(); }

    public static boolean longer(String value, int max) { return value != null && value.length() > max; }

    /** Missing, or longer than max without the spaces around it. */
    public static boolean unfit(String value, int max) { return value == null || value.isBlank() || value.trim().length() > max; }

    /** No more decimals than the currency has. */
    public static boolean fits(BigDecimal amount, int decimals) { return amount.stripTrailingZeros().scale() <= decimals; }

    /** For messages: 12 or 12.5, not 12.0000. */
    public static String plain(BigDecimal value) { return value.stripTrailingZeros().toPlainString(); }

    public static BigDecimal orZero(BigDecimal value) { return value == null ? BigDecimal.ZERO : value; }

    public static LocalDate firstOfMonth(LocalDate date) { return date.withDayOfMonth(1); }

    /** Codes are kept in capitals. */
    public static String code(String value) { return value == null ? "" : value.trim().toUpperCase(java.util.Locale.ROOT); }
}
