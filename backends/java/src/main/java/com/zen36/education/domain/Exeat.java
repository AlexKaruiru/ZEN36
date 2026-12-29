package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.UUID;

/** A boarder who left for a while: out now, expected back at a time, and the return recorded at the gate. */
@Entity
@Table(name = "exeats", schema = "edu")
public class Exeat extends AuditableEntity {

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    @Column(name = "left_at", nullable = false)
    private OffsetDateTime leftAt;

    @Column(name = "expected_back", nullable = false)
    private OffsetDateTime expectedBack;

    @Column(name = "reason", nullable = false, length = 200)
    private String reason;

    @Column(name = "collected_by", length = 150)
    private String collectedBy;

    @Column(name = "returned_at")
    private OffsetDateTime returnedAt;

    protected Exeat() { }

    public Exeat(UUID studentId, OffsetDateTime leftAt, OffsetDateTime expectedBack, String reason, String collectedBy) {
        if (expectedBack == null || !expectedBack.isAfter(leftAt) || unfit(reason, 200) || longer(clean(collectedBy), 150)) {
            throw EduErrors.invalid("Exeat: a reason (200), collected by (150) and an expected return after leaving.").toException();
        }
        this.studentId = studentId;
        this.leftAt = leftAt;
        this.expectedBack = expectedBack.withOffsetSameInstant(ZoneOffset.UTC);
        this.reason = reason.strip();
        this.collectedBy = clean(collectedBy);
    }

    public void cameBack(OffsetDateTime at) {
        if (returnedAt != null || at.isBefore(leftAt)) {
            throw EduErrors.invalid("Already back, or the return is before leaving.").toException();
        }
        returnedAt = at;
    }

    public boolean overdue(OffsetDateTime now) { return returnedAt == null && expectedBack.isBefore(now); }

    public UUID getStudentId() { return studentId; }

    public OffsetDateTime getLeftAt() { return leftAt; }

    public OffsetDateTime getExpectedBack() { return expectedBack; }

    public String getReason() { return reason; }

    public String getCollectedBy() { return collectedBy; }

    public OffsetDateTime getReturnedAt() { return returnedAt; }
}
