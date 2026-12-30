package com.zen36.inventory.domain;


import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.Comparator;

/** So much of one batch. expiryDate: last day it may be used or sold; null: it does not expire. */
public record BatchQuantity(String code, LocalDate expiryDate, BigDecimal quantity) {

    /** What expires first; what does not expire comes last. */
    public static final Comparator<BatchQuantity> FIRST_EXPIRED =
        Comparator.comparing(BatchQuantity::expiryDate, Comparator.nullsLast(Comparator.naturalOrder())).thenComparing(BatchQuantity::code);
}
