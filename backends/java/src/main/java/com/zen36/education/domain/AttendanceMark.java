package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.UUID;

/** A student in the class register of a day, once; taking the register again changes it. */
@Entity
@Table(name = "attendance_marks", schema = "edu")
public class AttendanceMark extends AuditableEntity {

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "stream_id", nullable = false)
    private UUID streamId;

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    @Convert(converter = AttendanceStatus.Column.class)
    @Column(name = "status", nullable = false)
    private AttendanceStatus status;

    @Column(name = "note", length = 200)
    private String note;

    @Column(name = "taken_by", nullable = false, length = 100)
    private String takenBy;

    protected AttendanceMark() { }

    public AttendanceMark(LocalDate date, UUID studentId) {
        this.date = date;
        this.studentId = studentId;
    }

    public void set(UUID stream, AttendanceStatus newStatus, String newNote, String by) {
        streamId = stream;
        status = newStatus;
        note = clean(newNote);
        takenBy = by;
    }

    public LocalDate getDate() { return date; }

    public UUID getStreamId() { return streamId; }

    public UUID getStudentId() { return studentId; }

    public AttendanceStatus getStatus() { return status; }

    public String getNote() { return note; }

    public String getTakenBy() { return takenBy; }
}
