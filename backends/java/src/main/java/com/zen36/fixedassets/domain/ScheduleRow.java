package com.zen36.fixedassets.domain;


import java.math.BigDecimal;
import java.time.LocalDate;

/** One month of a depreciation projection. */
public record ScheduleRow(LocalDate month, BigDecimal charge, BigDecimal accumulated, BigDecimal netBookValue) { }
