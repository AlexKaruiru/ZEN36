package com.zen36.desk.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;

/** A public holiday or another day nobody works. */
@Entity
@Table(name = "closed_days", schema = "desk")
public class ClosedDay extends AuditableEntity {

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    protected ClosedDay() { }

    public ClosedDay(LocalDate date, String name) {
        if (DeskErrors.unfitText(name, 100)) {
            throw DeskErrors.invalid("Give the closed day a name of up to 100 characters.").toException();
        }
        this.date = date;
        this.name = name.strip();
    }

    public LocalDate getDate() { return date; }

    public String getName() { return name; }
}
