package com.zen36.crm.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.LocalDate;
import java.util.Objects;
import java.util.UUID;
import java.util.stream.Stream;

/** A call, meeting, e-mail, task or note on exactly one lead, account or opportunity. */
@Entity
@Table(name = "activities", schema = "crm")
public class Activity extends AuditableEntity {

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private ActivityKind kind;

    @Column(name = "subject", nullable = false, length = 200)
    private String subject;

    @Column(name = "notes", length = 2000)
    private String notes;

    @Column(name = "due_on")
    private LocalDate dueOn;

    @Column(name = "assigned_to", length = 100)
    private String assignedTo;

    @Column(name = "lead_id")
    private UUID leadId;

    @Column(name = "account_id")
    private UUID accountId;

    @Column(name = "opportunity_id")
    private UUID opportunityId;

    @Column(name = "done_on")
    private LocalDate doneOn;

    @Column(name = "outcome", length = 1000)
    private String outcome;

    protected Activity() { }

    /** The one record it is about; the other two are null. */
    public record About(UUID leadId, UUID accountId, UUID opportunityId) { }

    public static Activity create(ActivityKind kind, About about, String subject, String notes, LocalDate dueOn, String assignedTo, LocalDate today) {
        if (Stream.of(about.leadId(), about.accountId(), about.opportunityId()).filter(Objects::nonNull).count() != 1) {
            throw CrmErrors.ACTIVITY_TARGET_REQUIRED.toException();
        }
        var activity = new Activity();
        activity.kind = kind;
        activity.leadId = about.leadId();
        activity.accountId = about.accountId();
        activity.opportunityId = about.opportunityId();
        activity.change(subject, notes, dueOn, assignedTo);
        activity.doneOn = kind == ActivityKind.Note ? today : null; // a note is a record of something that happened
        return activity;
    }

    public void change(String subject, String notes, LocalDate dueOn, String assignedTo) {
        checkOpen();
        this.subject = CrmErrors.text(subject, 200);
        this.notes = CrmErrors.optional(notes, 2000);
        this.assignedTo = CrmErrors.optional(assignedTo, 100);
        this.dueOn = dueOn;
    }

    public void complete(LocalDate on, String outcome) {
        checkOpen();
        this.outcome = CrmErrors.optional(outcome, 1000);
        doneOn = on;
    }

    private void checkOpen() {
        if (doneOn != null) {
            throw CrmErrors.ACTIVITY_DONE.toException();
        }
    }

    public UUID aboutId() { return leadId != null ? leadId : accountId != null ? accountId : opportunityId; }

    public boolean isOverdue(LocalDate today) { return doneOn == null && dueOn != null && dueOn.isBefore(today); }

    public ActivityKind getKind() { return kind; }

    public String getSubject() { return subject; }

    public String getNotes() { return notes; }

    public LocalDate getDueOn() { return dueOn; }

    public String getAssignedTo() { return assignedTo; }

    public UUID getLeadId() { return leadId; }

    public UUID getAccountId() { return accountId; }

    public UUID getOpportunityId() { return opportunityId; }

    public LocalDate getDoneOn() { return doneOn; }

    public String getOutcome() { return outcome; }
}
