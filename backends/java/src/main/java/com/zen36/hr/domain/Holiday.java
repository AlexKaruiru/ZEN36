package com.zen36.hr.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;

/** A public holiday, or another day nobody has to work. */
@Entity
@Table(name = "holidays", schema = "hr")
public class Holiday extends AuditableEntity {

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    /** On the same day every year, from Date on. Easter and the like are entered per year. */
    @Column(name = "every_year", nullable = false)
    private boolean everyYear;

    protected Holiday() { }

    public static Holiday create(LocalDate date, String name, boolean everyYear) {
        var holiday = new Holiday();
        holiday.date = date;
        holiday.name = HrErrors.text(name, 100, HrErrors.invalid("Give the holiday a name of up to 100 characters."));
        holiday.everyYear = everyYear;
        return holiday;
    }

    public boolean isOn(LocalDate day) {
        return day.equals(date) || (everyYear && day.isAfter(date) && day.getMonth() == date.getMonth() && day.getDayOfMonth() == date.getDayOfMonth());
    }

    public LocalDate getDate() { return date; }

    public String getName() { return name; }

    public boolean isEveryYear() { return everyYear; }
}
