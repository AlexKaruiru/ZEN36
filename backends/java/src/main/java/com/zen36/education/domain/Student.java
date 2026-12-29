package com.zen36.education.domain;

import static com.zen36.education.domain.EduErrors.checkedCode;
import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.Objects;
import java.util.stream.Collectors;
import java.util.stream.Stream;

/** A student; the admission number is the student ID. The customer code is the student's own account in receivables. */
@Entity
@Table(name = "students", schema = "edu")
public class Student extends AuditableEntity {

    @Column(name = "admission_no", nullable = false, length = 12)
    private String admissionNo;

    @Column(name = "first_name", nullable = false, length = 60)
    private String firstName;

    @Column(name = "last_name", nullable = false, length = 60)
    private String lastName;

    @Column(name = "other_names", length = 100)
    private String otherNames;

    @Column(name = "gender", length = 1)
    private String gender;

    @Column(name = "date_of_birth")
    private LocalDate dateOfBirth;

    @Column(name = "guardian_name", length = 150)
    private String guardianName;

    @Column(name = "guardian_phone", length = 30)
    private String guardianPhone;

    @Column(name = "guardian_email", length = 200)
    private String guardianEmail;

    @Column(name = "admitted_on", nullable = false)
    private LocalDate admittedOn;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private StudentStatus status;

    @Column(name = "left_on")
    private LocalDate leftOn;

    @Column(name = "customer_code", nullable = false, length = 20)
    private String customerCode;

    protected Student() { }

    /** What a user enters, and may correct later. */
    public record Details(String firstName, String lastName, String otherNames, String gender, LocalDate dateOfBirth, String guardianName, String guardianPhone, String guardianEmail) { }

    public Student(String admissionNo, String customerPrefix, LocalDate admittedOn, Details details) {
        this.admissionNo = checkedCode(admissionNo, 12, "Admission number");
        this.customerCode = customerPrefix + this.admissionNo;
        this.admittedOn = admittedOn;
        this.status = StudentStatus.Active;
        change(details);
    }

    public final void change(Details d) {
        var wantedGender = clean(code(d.gender()));
        if (admittedOn == null || unfit(d.firstName(), 60) || unfit(d.lastName(), 60) || longer(clean(d.otherNames()), 100) || longer(clean(d.guardianName()), 150)
            || longer(clean(d.guardianPhone()), 30) || longer(clean(d.guardianEmail()), 200) || wantedGender != null && !Dormitory.GENDERS.contains(wantedGender)) {
            throw EduErrors.invalid("Student: first and last name up to 60 characters, gender M or F, guardian name 150, phone 30, e-mail 200.").toException();
        }
        firstName = d.firstName().strip();
        lastName = d.lastName().strip();
        otherNames = clean(d.otherNames());
        gender = wantedGender;
        dateOfBirth = d.dateOfBirth();
        guardianName = clean(d.guardianName());
        guardianPhone = clean(d.guardianPhone());
        guardianEmail = clean(d.guardianEmail());
    }

    public void leave(StudentStatus as, LocalDate on) {
        if (!isActive() || as == null || as == StudentStatus.Active || on == null || on.isBefore(admittedOn)) {
            throw EduErrors.invalid("Only an active student can leave or graduate, on or after the admission date.").toException();
        }
        status = as;
        leftOn = on;
    }

    public boolean isActive() { return status == StudentStatus.Active; }

    public String fullName() { return Stream.of(firstName, otherNames, lastName).filter(Objects::nonNull).collect(Collectors.joining(" ")); }

    public String getAdmissionNo() { return admissionNo; }

    public String getFirstName() { return firstName; }

    public String getLastName() { return lastName; }

    public String getOtherNames() { return otherNames; }

    public String getGender() { return gender; }

    public LocalDate getDateOfBirth() { return dateOfBirth; }

    public String getGuardianName() { return guardianName; }

    public String getGuardianPhone() { return guardianPhone; }

    public String getGuardianEmail() { return guardianEmail; }

    public LocalDate getAdmittedOn() { return admittedOn; }

    public StudentStatus getStatus() { return status; }

    public LocalDate getLeftOn() { return leftOn; }

    public String getCustomerCode() { return customerCode; }
}
