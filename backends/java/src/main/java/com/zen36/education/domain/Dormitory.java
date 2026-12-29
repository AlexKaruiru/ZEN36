package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.List;
import java.util.Set;

/** A dormitory or hostel with a number of beds; gender M or F limits who sleeps there. */
@Entity
@Table(name = "dormitories", schema = "edu")
public class Dormitory extends AuditableEntity {

    static final Set<String> GENDERS = Set.of("M", "F");

    @Column(name = "code", nullable = false, length = 20)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "gender", length = 1)
    private String gender;

    @Column(name = "capacity", nullable = false)
    private int capacity;

    @Column(name = "campus", length = 20)
    private String campus;

    @Column(name = "is_active", nullable = false)
    private boolean isActive = true;

    protected Dormitory() { }

    public Dormitory(String code, String name, String gender, int capacity, String campus) {
        this.code = checkedCode(code, 20, "Dormitory code");
        var only = clean(code(gender));
        if (unfit(name, 100) || only != null && !GENDERS.contains(only)) {
            throw EduErrors.invalid("Dormitory: a name and gender M, F or none.").toException();
        }
        this.name = name.strip();
        this.gender = only;
        this.campus = EduErrors.unit(campus);
        change(capacity, true);
    }

    public final void change(int beds, boolean active) {
        if (beds < 1 || beds > 2000) {
            throw EduErrors.invalid("Capacity 1-2000 beds.").toException();
        }
        capacity = beds;
        isActive = active;
    }

    /** taken: the beds of the others there in the term, null for one without a bed number. */
    public void checkRoomFor(Student student, String bedNo, List<String> taken) {
        if (gender != null && student.getGender() != null && !gender.equals(student.getGender())) {
            throw EduErrors.invalid(name + " is for gender " + gender + ".").toException();
        }
        if (taken.size() >= capacity) {
            throw EduErrors.invalid(name + " is full (" + capacity + " beds).").toException();
        }
        var bed = clean(code(bedNo));
        if (bed != null && (bed.length() > 10 || taken.contains(bed))) {
            throw EduErrors.invalid("Bed " + bed + " in " + name + " is taken (or longer than 10 characters).").toException();
        }
    }

    public String getCode() { return code; }

    public String getName() { return name; }

    public String getGender() { return gender; }

    public int getCapacity() { return capacity; }

    public String getCampus() { return campus; }

    public boolean isActive() { return isActive; }
}
