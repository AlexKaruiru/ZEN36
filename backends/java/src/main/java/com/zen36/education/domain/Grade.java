package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A class level, e.g. Grade 6. The level orders grades and says where students move up to (level + 1). */
@Entity
@Table(name = "grades", schema = "edu")
public class Grade extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 10)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "level", nullable = false)
    private int level;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected Grade() { }

    public Grade(String code, String name, int level) {
        this.code = checkedCode(code, 10, "Grade code");
        change(name, level, true);
    }

    public final void change(String newName, int newLevel, boolean active) {
        if (newLevel < 0 || newLevel > 30 || unfit(newName, 100)) {
            throw EduErrors.invalid("Grade: a name and a level 0-30.").toException();
        }
        name = newName.strip();
        level = newLevel;
        isActive = active;
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public int getLevel() { return level; }

    public boolean isActive() { return isActive; }
}
