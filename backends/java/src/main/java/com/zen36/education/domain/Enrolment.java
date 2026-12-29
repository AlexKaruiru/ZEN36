package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** The stream a student is in for a year. Results rank students by these. */
@Entity
@Table(name = "enrolments", schema = "edu")
public class Enrolment {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "stream_id", nullable = false)
    private UUID streamId;

    protected Enrolment() { }

    public Enrolment(UUID studentId, int year, UUID streamId) {
        this.studentId = studentId;
        this.year = year;
        this.streamId = streamId;
    }

    public void moveTo(UUID stream) { streamId = stream; }

    public UUID getId() { return id; }

    public UUID getStudentId() { return studentId; }

    public int getYear() { return year; }

    public UUID getStreamId() { return streamId; }
}
