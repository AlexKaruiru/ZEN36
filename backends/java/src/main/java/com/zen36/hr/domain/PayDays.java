package com.zen36.hr.domain;

import java.math.BigDecimal;
import java.math.RoundingMode;

/** The working days of a month, and those of them that are not paid. */
public record PayDays(BigDecimal working, BigDecimal notEmployed, BigDecimal unpaidLeave, BigDecimal absent, BigDecimal suspended) {

    public static final PayDays ALL = new PayDays(BigDecimal.ZERO, BigDecimal.ZERO, BigDecimal.ZERO, BigDecimal.ZERO, BigDecimal.ZERO);

    private BigDecimal paid() { return working.subtract(notEmployed).subtract(unpaidLeave).subtract(absent).subtract(suspended).max(BigDecimal.ZERO); }

    boolean isWhole() { return working.signum() == 0 || paid().compareTo(working) >= 0; }

    /** What part of a monthly amount is due. */
    BigDecimal due(BigDecimal month, int decimals) { return isWhole() ? month : month.multiply(paid()).divide(working, decimals, RoundingMode.HALF_UP); }
}
