package com.zen36.sharedkernel;

import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneId;
import java.time.ZoneOffset;

/**
 * The company's own day. Moments are stored in UTC, but "today", a document's date and the start of a day follow the company's time zone (setting
 * zen36.company.time-zone): at 01:00 in Nairobi it is still yesterday in UTC.
 */
public final class BusinessTime {
    public static final String DEFAULT_ZONE = "Africa/Nairobi";
    private static volatile ZoneId zone = ZoneId.of(DEFAULT_ZONE);

    private BusinessTime() {}

    /** One zone per installation, set once when the application starts. An unknown zone stops the start: a wrong day would reach invoices unnoticed. */
    public static void use(String name) { zone = ZoneId.of(name == null || name.isBlank() ? DEFAULT_ZONE : name.strip()); }

    public static LocalDate today() { return LocalDate.now(zone); }

    public static LocalDate dayOf(OffsetDateTime at) { return at.atZoneSameInstant(zone).toLocalDate(); }

    public static OffsetDateTime local(OffsetDateTime at) { return at.atZoneSameInstant(zone).toOffsetDateTime(); }

    /** The moment (UTC) this day begins for the company. */
    public static OffsetDateTime startOf(LocalDate day) { return day.atStartOfDay(zone).toOffsetDateTime().withOffsetSameInstant(ZoneOffset.UTC); }
}
