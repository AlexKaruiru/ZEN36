package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** How many lessons a week a stream has of a subject. */
@Entity
@Table(name = "timetable_requirements", schema = "edu")
public class TimetableRequirement {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "timetable_id", nullable = false)
    private UUID timetableId;

    @Column(name = "stream_id", nullable = false)
    private UUID streamId;

    @Column(name = "subject_id", nullable = false)
    private UUID subjectId;

    @Column(name = "lessons_per_week", nullable = false)
    private int lessonsPerWeek;

    protected TimetableRequirement() { }

    public TimetableRequirement(UUID timetableId, UUID streamId, UUID subjectId, int lessonsPerWeek) {
        this.timetableId = timetableId;
        this.streamId = streamId;
        this.subjectId = subjectId;
        this.lessonsPerWeek = lessonsPerWeek;
    }

    public UUID getId() { return id; }

    public UUID getTimetableId() { return timetableId; }

    public UUID getStreamId() { return streamId; }

    public UUID getSubjectId() { return subjectId; }

    public int getLessonsPerWeek() { return lessonsPerWeek; }
}
