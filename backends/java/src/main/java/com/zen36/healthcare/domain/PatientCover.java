package com.zen36.healthcare.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.UUID;

/** A patient's membership with a payer. */
@Entity
@Table(name = "patient_covers", schema = "hms")
public class PatientCover {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "patient_id", nullable = false)
    private Patient parent;

    @Column(name = "payer_code", nullable = false, length = 20)
    private String payerCode;

    @Column(name = "member_no", nullable = false, length = 50)
    private String memberNo;

    @Column(name = "valid_to")
    private LocalDate validTo;

    protected PatientCover() { }

    PatientCover(Patient parent, String payerCode) {
        this.parent = parent;
        this.payerCode = payerCode;
    }

    void set(String newMemberNo, LocalDate until) {
        memberNo = newMemberNo;
        validTo = until;
    }

    public boolean validOn(LocalDate day) { return validTo == null || !validTo.isBefore(day); }

    public UUID getId() { return id; }

    public String getPayerCode() { return payerCode; }

    public String getMemberNo() { return memberNo; }

    public LocalDate getValidTo() { return validTo; }
}
