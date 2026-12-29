package com.zen36.sharedkernel;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertThrows;

import java.time.DateTimeException;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import org.junit.jupiter.api.Test;

class BusinessTimeTests {
    @Test
    void early_morning_in_nairobi_is_already_the_new_day() {
        assertEquals(LocalDate.of(2027, 2, 1), BusinessTime.dayOf(OffsetDateTime.parse("2027-01-31T22:30:00Z")));
        assertEquals(LocalDate.of(2027, 1, 31), BusinessTime.dayOf(OffsetDateTime.parse("2027-01-31T20:59:59Z")));
        assertEquals(OffsetDateTime.parse("2027-01-31T21:00:00Z"), BusinessTime.startOf(LocalDate.of(2027, 2, 1)));
    }

    @Test
    void an_unknown_zone_is_refused() { assertThrows(DateTimeException.class, () -> BusinessTime.use("Africa/Nowhere")); }
}
