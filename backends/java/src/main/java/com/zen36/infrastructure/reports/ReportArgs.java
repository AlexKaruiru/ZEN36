package com.zen36.infrastructure.reports;

import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.Map;

/** The values of a report's parameters, checked and converted; null for one that was left out. */
public record ReportArgs(Map<String, Object> values) {

    public LocalDate date(String name) { return (LocalDate) values.get(name); }

    public String text(String name) { return (String) values.get(name); }

    public BigDecimal number(String name) { return (BigDecimal) values.get(name); }

    public Boolean flag(String name) { return (Boolean) values.get(name); }
}
