package com.zen36.healthcare.domain;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.util.UUID;

/** A booked slot with a clinician; arriving opens the visit. */
@Entity
@Table(name = "appointments", schema = "hms")
public class Appointment extends AuditableEntity {

    @Column(name = "patient_id", nullable = false)
    private UUID patientId;

    @Column(name = "clinician", nullable = false, length = 100)
    private String clinician;

    @Column(name = "starts_at", nullable = false)
    private OffsetDateTime startsAt;

    @Column(name = "minutes", nullable = false)
    private int minutes;

    @Column(name = "reason", length = 500)
    private String reason;

    @Column(name = "branch", length = 50)
    private String branch;

    @Convert(converter = AppointmentStatus.Column.class)
    @Column(name = "status", nullable = false)
    private AppointmentStatus status;

    @Column(name = "visit_no", length = 20)
    private String visitNo;

    protected Appointment() { }

    public Appointment(UUID patientId, String clinician, OffsetDateTime startsAt, int minutes, String reason, String branch) {
        this.patientId = patientId;
        this.clinician = clinician;
        this.startsAt = startsAt;
        this.minutes = minutes;
        this.reason = clean(reason);
        this.branch = clean(branch);
        this.status = AppointmentStatus.Booked;
    }

    public OffsetDateTime endsAt() { return startsAt.plusMinutes(minutes); }

    public void arrived(String openVisitNo) {
        status = AppointmentStatus.Arrived;
        visitNo = openVisitNo;
    }

    public void close(boolean noShow) { status = noShow ? AppointmentStatus.NoShow : AppointmentStatus.Cancelled; }

    public UUID getPatientId() { return patientId; }

    public String getClinician() { return clinician; }

    public OffsetDateTime getStartsAt() { return startsAt; }

    public int getMinutes() { return minutes; }

    public String getReason() { return reason; }

    public String getBranch() { return branch; }

    public AppointmentStatus getStatus() { return status; }

    public String getVisitNo() { return visitNo; }
}
