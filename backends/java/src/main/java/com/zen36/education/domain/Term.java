package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Checks;
import jakarta.persistence.*;
import java.time.LocalDate;

/** A school term ("2027-T1"). Exams and fees belong to a term; the year groups terms. */
@Entity
@Table(name = "terms", schema = "edu")
public class Term extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "number", nullable = false)
    private int number;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "start_date", nullable = false)
    private LocalDate startDate;

    @Column(name = "end_date", nullable = false)
    private LocalDate endDate;

    protected Term() { }

    public Term(String code, int year, int number, String name, LocalDate start, LocalDate end) {
        this.code = checkedCode(code, 20, "Term code");
        if (year < 2000 || year > 2200 || number < 1 || number > 4 || unfit(name, start, end)) {
            throw EduErrors.invalid("Term: year 2000-2200, number 1-4, a name and an end date on or after the start.").toException();
        }
        this.year = year;
        this.number = number;
        set(name, start, end);
    }

    private static boolean unfit(String name, LocalDate start, LocalDate end) { return Checks.unfit(name, 100) || start == null || end == null || end.isBefore(start); }

    private void set(String newName, LocalDate start, LocalDate end) {
        name = newName.strip();
        startDate = start;
        endDate = end;
    }

    public void change(String newName, LocalDate start, LocalDate end) {
        if (unfit(newName, start, end)) {
            throw EduErrors.invalid("Term: a name and an end date on or after the start.").toException();
        }
        set(newName, start, end);
    }

    public boolean includes(LocalDate day) { return !day.isBefore(startDate) && !day.isAfter(endDate); }

    public String getCode() { return code; }

    public int getYear() { return year; }

    public int getNumber() { return number; }

    public String getName() { return name; }

    public LocalDate getStartDate() { return startDate; }

    public LocalDate getEndDate() { return endDate; }
}
