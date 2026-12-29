package com.zen36.hr.domain;

import java.math.BigDecimal;

/** To take from a final pay: something not given back. */
public record PayCharge(String name, BigDecimal amount, String accountCode) { }
