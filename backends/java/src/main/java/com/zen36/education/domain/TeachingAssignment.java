package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.education.domain.EduErrors.checkedText;
import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.Locale;
import java.util.Objects;
import java.util.UUID;

/** Who teaches a subject in a stream for a year; without a subject: the class teacher. With the teacher's sign-in, only they (or an exam manager) enter the marks. */
@Entity
@Table(name = "teaching_assignments", schema = "edu")
public class TeachingAssignment extends AuditableEntity {

    @Column(name = "year", nullable = false)
    private int year;

    @Column(name = "stream_id", nullable = false)
    private UUID streamId;

    @Column(name = "subject_id")
    private UUID subjectId;

    @Column(name = "staff_no", nullable = false, length = 20)
    private String staffNo;

    @Column(name = "teacher_name", nullable = false, length = 150)
    private String teacherName;

    @Column(name = "user_name", length = 100)
    private String userName;

    protected TeachingAssignment() { }

    public TeachingAssignment(int year, UUID streamId, UUID subjectId) {
        this.year = year;
        this.streamId = streamId;
        this.subjectId = subjectId;
    }

    public void assign(String newStaffNo, String newTeacherName, String newUserName) {
        staffNo = checkedCode(newStaffNo, 20, "Staff number");
        teacherName = checkedText(newTeacherName, 150, "Teacher name");
        userName = clean(newUserName) == null ? null : clean(newUserName).toLowerCase(Locale.ROOT);
    }

    public boolean teaches(UUID stream, UUID subject) { return streamId.equals(stream) && Objects.equals(subjectId, subject); }

    /** Signs in with this name. */
    public boolean isUser(String name) { return userName != null && userName.equalsIgnoreCase(name); }

    public int getYear() { return year; }

    public UUID getStreamId() { return streamId; }

    public UUID getSubjectId() { return subjectId; }

    public String getStaffNo() { return staffNo; }

    public String getTeacherName() { return teacherName; }

    public String getUserName() { return userName; }
}
