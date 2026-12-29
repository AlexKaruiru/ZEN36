package com.zen36.hr.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.UUID;

/** What HR says about somebody's day, whatever the clock says. */
@Entity
@Table(name = "attendance_notes", schema = "hr")
public class AttendanceNote extends AuditableEntity {

    @Column(name = "employee_id", nullable = false)
    private UUID employeeId;

    @Column(name = "day", nullable = false)
    private LocalDate day;

    @Enumerated(EnumType.STRING)
    @Column(name = "mark", nullable = false, length = 20)
    private AttendanceMark mark;

    @Column(name = "note", length = 300)
    private String note;

    protected AttendanceNote() { }

    public AttendanceNote(UUID employeeId, LocalDate day) {
        this.employeeId = employeeId;
        this.day = day;
    }

    public void set(AttendanceMark mark, String note) {
        var clean = clean(note);
        if (longer(clean, 300) || (mark == AttendanceMark.Excused && clean == null)) {
            throw HrErrors.invalid("An excused day needs a note; notes are at most 300 characters.").toException();
        }
        this.mark = mark;
        this.note = clean;
    }

    public UUID getEmployeeId() { return employeeId; }

    public LocalDate getDay() { return day; }

    public AttendanceMark getMark() { return mark; }

    public String getNote() { return note; }
}
