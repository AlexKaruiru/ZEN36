package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A subject; the department (Sciences, Languages ...) is for timetables and reports. */
@Entity
@Table(name = "subjects", schema = "edu")
public class Subject extends AuditableEntity {

    @Column(name = "code", nullable = false, length = 10)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    /** Academic department (Sciences, Languages, Humanities...) for department timetables and reports. */
    @Column(name = "department", length = 50)
    private String department;

    protected Subject() { }

    public Subject(String code, String name, String department) {
        this.code = checkedCode(code, 10, "Subject code");
        change(name, department, true);
    }

    public final void change(String newName, String newDepartment, boolean active) {
        if (unfit(newName, 100) || longer(clean(newDepartment), 50)) {
            throw EduErrors.invalid("Subject: a name up to 100 characters, department up to 50.").toException();
        }
        name = newName.strip();
        department = clean(newDepartment);
        isActive = active;
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public boolean isActive() { return isActive; }

    public String getDepartment() { return department; }
}
