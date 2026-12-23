package com.zen36.ledger.domain;

import java.math.BigDecimal;
import java.util.Collection;
import java.util.function.Function;

/** Small text and amount helpers the ledger entities share. */
public final class Rules {

    private Rules() { }

    public static boolean blank(String value) { return value == null || value.isBlank(); }

    /** Trimmed, or null when blank. */
    public static String clean(String value) { return blank(value) ? null : value.trim(); }

    /** Trimmed upper-case code ("" for null). */
    public static String code(String value) { return value == null ? "" : value.trim().toUpperCase(); }

    public static BigDecimal zero(BigDecimal value) { return value == null ? BigDecimal.ZERO : value; }

    /** No more than this many decimals (trailing zeros do not count). */
    public static boolean fits(BigDecimal value, int decimals) { return value.stripTrailingZeros().scale() <= decimals; }

    public static <T> BigDecimal sum(Collection<T> items, Function<T, BigDecimal> amount) {
        return items.stream().map(amount).reduce(BigDecimal.ZERO, BigDecimal::add);
    }
}
