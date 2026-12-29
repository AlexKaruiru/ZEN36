package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** A lesson in the week of a timetable; day 1 is Monday. */
@Entity
@Table(name = "timetable_lessons", schema = "edu")
public class TimetableLesson {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "timetable_id", nullable = false)
    private UUID timetableId;

    @Column(name = "day", nullable = false)
    private int day;

    @Column(name = "period", nullable = false)
    private int period;

    @Column(name = "stream_id", nullable = false)
    private UUID streamId;

    @Column(name = "subject_id", nullable = false)
    private UUID subjectId;

    @Column(name = "staff_no", nullable = false, length = 20)
    private String staffNo;

    @Column(name = "teacher_name", nullable = false, length = 150)
    private String teacherName;

    protected TimetableLesson() { }

    public TimetableLesson(UUID timetableId, TimetableGenerator.Placed placed, String teacherName) {
        this.timetableId = timetableId;
        this.streamId = placed.lesson().streamId();
        this.subjectId = placed.lesson().subjectId();
        this.staffNo = placed.lesson().staffNo();
        this.teacherName = teacherName;
        moveTo(placed.day(), placed.period());
    }

    public final void moveTo(int toDay, int toPeriod) {
        day = toDay;
        period = toPeriod;
    }

    public TimetableGenerator.Placed placed() { return new TimetableGenerator.Placed(new TimetableGenerator.Lesson(streamId, subjectId, staffNo), day, period); }

    public UUID getId() { return id; }

    public UUID getTimetableId() { return timetableId; }

    public int getDay() { return day; }

    public int getPeriod() { return period; }

    public UUID getStreamId() { return streamId; }

    public UUID getSubjectId() { return subjectId; }

    public String getStaffNo() { return staffNo; }

    public String getTeacherName() { return teacherName; }
}
