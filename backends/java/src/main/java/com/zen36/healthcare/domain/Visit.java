package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.temporal.ChronoUnit;
import java.util.UUID;

/** One encounter: outpatient, or inpatient once admitted to a bed. Charges collect while it is open; billing closes it with an invoice to the patient and one to the
 * payer for their shares. */
@Entity
@Table(name = "visits", schema = "hms")
public class Visit extends AuditableEntity {

    @Column(name = "visit_no", nullable = false, length = 20)
    private String visitNo;

    @Column(name = "patient_id", nullable = false)
    private UUID patientId;

    @Convert(converter = VisitType.Column.class)
    @Column(name = "type", nullable = false)
    private VisitType type;

    @Convert(converter = VisitStage.Column.class)
    @Column(name = "stage", nullable = false)
    private VisitStage stage;

    @Column(name = "payer_code", nullable = false, length = 20)
    private String payerCode;

    @Column(name = "member_no", length = 50)
    private String memberNo;

    @Column(name = "pre_auth_no", length = 50)
    private String preAuthNo;

    @Column(name = "branch", length = 50)
    private String branch;

    @Column(name = "started_at", nullable = false)
    private OffsetDateTime startedAt;

    @Column(name = "ward_id")
    private UUID wardId;

    @Column(name = "bed_no", length = 10)
    private String bedNo;

    @Column(name = "admitted_at")
    private OffsetDateTime admittedAt;

    @Column(name = "discharged_at")
    private OffsetDateTime dischargedAt;

    @Column(name = "closed_at")
    private OffsetDateTime closedAt;

    protected Visit() { }

    public Visit(String visitNo, UUID patientId, String payerCode, String memberNo, String branch, OffsetDateTime startedAt) {
        this.visitNo = visitNo;
        this.patientId = patientId;
        this.payerCode = payerCode;
        this.memberNo = memberNo;
        this.branch = clean(branch);
        this.startedAt = startedAt;
        this.type = VisitType.Outpatient;
        this.stage = VisitStage.Triage;
    }

    public boolean isOpen() { return closedAt == null; }

    public boolean inBed() { return admittedAt != null && dischargedAt == null; }

    /** Ward only, and always, while the patient is in a bed. */
    public void moveTo(VisitStage to) {
        if (to == null || inBed() != (to == VisitStage.Ward)) {
            throw HmsErrors.invalid("Stage: Ward only (and always) while the patient is in a bed.").toException();
        }
        stage = to;
    }

    public void setPreAuth(String number) {
        if (longer(clean(number), 50)) {
            throw HmsErrors.invalid("Pre-authorisation number: up to 50 characters.").toException();
        }
        preAuthNo = clean(number);
    }

    /** Into a bed, or into another one. */
    public void admit(UUID toWardId, String toBedNo, OffsetDateTime at) {
        if (!inBed()) {
            type = VisitType.Inpatient;
            admittedAt = at;
            dischargedAt = null;
            stage = VisitStage.Ward;
        }
        wardId = toWardId;
        bedNo = toBedNo;
    }

    public void discharge(OffsetDateTime at) {
        dischargedAt = at;
        stage = VisitStage.Billing;
    }

    public void close(OffsetDateTime at) { closedAt = at; }

    /** Open again because an invoice was rejected: charges can be corrected and billed once more. */
    public void reopen() {
        closedAt = null;
        stage = VisitStage.Billing;
    }

    /** Nights in bed (at least one), counted by calendar date. */
    public int bedDays(LocalDate until) {
        return admittedAt == null ? 0 : Math.toIntExact(Math.max(1, ChronoUnit.DAYS.between(admittedAt.withOffsetSameInstant(ZoneOffset.UTC).toLocalDate(), until)));
    }

    public String getVisitNo() { return visitNo; }

    public UUID getPatientId() { return patientId; }

    public VisitType getType() { return type; }

    public VisitStage getStage() { return stage; }

    public String getPayerCode() { return payerCode; }

    public String getMemberNo() { return memberNo; }

    public String getPreAuthNo() { return preAuthNo; }

    public String getBranch() { return branch; }

    public OffsetDateTime getStartedAt() { return startedAt; }

    public UUID getWardId() { return wardId; }

    public String getBedNo() { return bedNo; }

    public OffsetDateTime getAdmittedAt() { return admittedAt; }

    public OffsetDateTime getDischargedAt() { return dischargedAt; }

    public OffsetDateTime getClosedAt() { return closedAt; }
}
