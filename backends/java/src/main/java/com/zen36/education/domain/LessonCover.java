package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.UUID;

/** Who takes one lesson on one date while its teacher is away; nobody when no teacher is free. */
@Entity
@Table(name = "lesson_covers", schema = "edu")
public class LessonCover {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "timetable_id", nullable = false)
    private UUID timetableId;

    @Column(name = "date", nullable = false)
    private LocalDate date;

    @Column(name = "period", nullable = false)
    private int period;

    @Column(name = "stream_id", nullable = false)
    private UUID streamId;

    @Column(name = "subject_id", nullable = false)
    private UUID subjectId;

    @Column(name = "absent_staff_no", nullable = false, length = 20)
    private String absentStaffNo;

    @Column(name = "cover_staff_no", length = 20)
    private String coverStaffNo;

    @Column(name = "cover_name", length = 150)
    private String coverName;

    protected LessonCover() { }

    /** staffNo and name: null when nobody is free. */
    public LessonCover(LocalDate date, TimetableLesson lesson, String staffNo, String name) {
        this.timetableId = lesson.getTimetableId();
        this.date = date;
        this.period = lesson.getPeriod();
        this.streamId = lesson.getStreamId();
        this.subjectId = lesson.getSubjectId();
        this.absentStaffNo = lesson.getStaffNo();
        this.coverStaffNo = staffNo;
        this.coverName = name;
    }

    public UUID getId() { return id; }

    public UUID getTimetableId() { return timetableId; }

    public LocalDate getDate() { return date; }

    public int getPeriod() { return period; }

    public UUID getStreamId() { return streamId; }

    public UUID getSubjectId() { return subjectId; }

    public String getAbsentStaffNo() { return absentStaffNo; }

    public String getCoverStaffNo() { return coverStaffNo; }

    public String getCoverName() { return coverName; }
}
