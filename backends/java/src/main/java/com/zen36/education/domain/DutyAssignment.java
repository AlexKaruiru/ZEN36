package com.zen36.education.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.UUID;

/** One teacher on duty in one slot of a roster. */
@Entity
@Table(name = "duty_assignments", schema = "edu")
public class DutyAssignment {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "roster_id", nullable = false)
    private UUID rosterId;

    @Column(name = "from_date", nullable = false)
    private LocalDate fromDate;

    @Column(name = "to_date", nullable = false)
    private LocalDate toDate;

    @Column(name = "staff_no", nullable = false, length = 20)
    private String staffNo;

    @Column(name = "teacher_name", nullable = false, length = 150)
    private String teacherName;

    protected DutyAssignment() { }

    public DutyAssignment(UUID rosterId, DutyRoster.Slot slot, DutyPlanner.Teacher teacher) {
        this.rosterId = rosterId;
        this.fromDate = slot.from();
        this.toDate = slot.to();
        handOver(teacher);
    }

    public final void handOver(DutyPlanner.Teacher to) {
        staffNo = to.staffNo();
        teacherName = to.name();
    }

    public UUID getId() { return id; }

    public UUID getRosterId() { return rosterId; }

    public LocalDate getFromDate() { return fromDate; }

    public LocalDate getToDate() { return toDate; }

    public String getStaffNo() { return staffNo; }

    public String getTeacherName() { return teacherName; }
}
