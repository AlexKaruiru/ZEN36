package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.education.domain.EduErrors.checkedText;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.UUID;

/** A stream of a grade (Grade 6 East, Grade 6 West). The campus is the code of an organisation unit. */
@Entity
@Table(name = "streams", schema = "edu")
public class ClassStream extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "grade_id", nullable = false)
    private UUID gradeId;

    @Column(name = "name", nullable = false, length = 50)
    private String name;

    @Column(name = "campus", length = 20)
    private String campus;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected ClassStream() { }

    public ClassStream(String code, UUID gradeId, String name, String campus) {
        this.code = checkedCode(code, 20, "Stream code");
        this.gradeId = gradeId;
        change(name, campus, true);
    }

    public final void change(String newName, String newCampus, boolean active) {
        name = checkedText(newName, 50, "Stream name");
        campus = EduErrors.unit(newCampus);
        isActive = active;
    }

    public String getCode() { return code; }

    public UUID getGradeId() { return gradeId; }

    public String getName() { return name; }

    public String getCampus() { return campus; }

    public boolean isActive() { return isActive; }
}
