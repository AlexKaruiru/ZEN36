package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** A teacher who cannot teach on a day (1 is Monday), or only in one period of it. */
@Entity
@Table(name = "teacher_unavailability", schema = "edu")
public class TeacherUnavailability {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "timetable_id", nullable = false)
    private UUID timetableId;

    @Column(name = "staff_no", nullable = false, length = 20)
    private String staffNo;

    @Column(name = "day", nullable = false)
    private int day;

    @Column(name = "period")
    private Integer period;

    protected TeacherUnavailability() { }

    public TeacherUnavailability(UUID timetableId, TimetableGenerator.Busy busy) {
        this.timetableId = timetableId;
        this.staffNo = busy.staffNo();
        this.day = busy.day();
        this.period = busy.period();
    }

    public TimetableGenerator.Busy busy() { return new TimetableGenerator.Busy(staffNo, day, period); }

    public UUID getId() { return id; }

    public UUID getTimetableId() { return timetableId; }

    public String getStaffNo() { return staffNo; }

    public int getDay() { return day; }

    public Integer getPeriod() { return period; }
}
