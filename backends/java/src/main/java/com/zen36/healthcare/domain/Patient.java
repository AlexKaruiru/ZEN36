package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.Set;

/** A registered patient; the patient number is the hospital ID. Cash bills go to the patient's own customer in receivables. */
@Entity
@Table(name = "patients", schema = "hms")
public class Patient extends AuditableEntity {

    static final Set<String> GENDERS = Set.of("M", "F");

    @Column(name = "patient_no", nullable = false, length = 20)
    private String patientNo;

    @Column(name = "first_name", nullable = false, length = 100)
    private String firstName;

    @Column(name = "last_name", nullable = false, length = 100)
    private String lastName;

    @Column(name = "gender", nullable = false, length = 1)
    private String gender;

    @Column(name = "date_of_birth")
    private LocalDate dateOfBirth;

    @Column(name = "national_id", length = 30)
    private String nationalId;

    @Column(name = "phone", length = 30)
    private String phone;

    @Column(name = "next_of_kin_name", length = 200)
    private String nextOfKinName;

    @Column(name = "next_of_kin_phone", length = 30)
    private String nextOfKinPhone;

    @Column(name = "customer_code", nullable = false, length = 30)
    private String customerCode;

    @Convert(converter = PatientStatus.Column.class)
    @Column(name = "status", nullable = false)
    private PatientStatus status = PatientStatus.Active;

    @Column(name = "died_on")
    private LocalDate diedOn;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("payerCode")
    private List<PatientCover> covers = new ArrayList<>();

    protected Patient() { }

    /** What a user enters, and may correct later. */
    public record Details(String firstName, String lastName, String gender, LocalDate dateOfBirth, String nationalId, String phone, String nextOfKinName, String nextOfKinPhone) { }

    public Patient(String patientNo, Details details, String customerPrefix) {
        this.patientNo = code(patientNo);
        this.customerCode = customerPrefix + this.patientNo;
        change(details);
    }

    /** The number and the customer stay. */
    public final void change(Details d) {
        var g = code(d.gender());
        if (HmsErrors.unfitCode(patientNo, 20) || unfit(d.firstName(), 100) || unfit(d.lastName(), 100) || !GENDERS.contains(g) || longer(clean(d.nationalId()), 30) || longer(clean(d.phone()), 30)
            || longer(clean(d.nextOfKinName()), 200) || longer(clean(d.nextOfKinPhone()), 30)) {
            throw HmsErrors.invalid("Patient: number, first and last name, gender M/F; ID and phones up to 30 characters.").toException();
        }
        firstName = d.firstName().strip();
        lastName = d.lastName().strip();
        gender = g;
        dateOfBirth = d.dateOfBirth();
        nationalId = clean(d.nationalId());
        phone = clean(d.phone());
        nextOfKinName = clean(d.nextOfKinName());
        nextOfKinPhone = clean(d.nextOfKinPhone());
    }

    public String fullName() { return firstName + " " + lastName; }

    public void setCover(String payerCode, String memberNo, LocalDate validTo) {
        if (unfit(memberNo, 50)) {
            throw HmsErrors.invalid("Cover: the member number (up to 50 characters).").toException();
        }
        var cover = cover(payerCode);
        if (cover == null) {
            cover = new PatientCover(this, payerCode);
            covers.add(cover);
        }
        cover.set(memberNo.strip(), validTo);
    }

    /** Null without one. */
    public PatientCover cover(String payerCode) { return covers.stream().filter(c -> c.getPayerCode().equals(payerCode)).findFirst().orElse(null); }

    public void died(LocalDate on) {
        status = PatientStatus.Deceased;
        diedOn = on;
    }

    public boolean isAlive() { return status == PatientStatus.Active; }

    public List<PatientCover> getCovers() { return Collections.unmodifiableList(covers); }

    public String getPatientNo() { return patientNo; }

    public String getFirstName() { return firstName; }

    public String getLastName() { return lastName; }

    public String getGender() { return gender; }

    public LocalDate getDateOfBirth() { return dateOfBirth; }

    public String getNationalId() { return nationalId; }

    public String getPhone() { return phone; }

    public String getNextOfKinName() { return nextOfKinName; }

    public String getNextOfKinPhone() { return nextOfKinPhone; }

    public String getCustomerCode() { return customerCode; }

    public PatientStatus getStatus() { return status; }

    public LocalDate getDiedOn() { return diedOn; }
}
