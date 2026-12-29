package com.zen36.crm.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/** A customer's service request. The resolve-by time comes from the priority. */
@Entity
@Table(name = "tickets", schema = "crm")
public class Ticket extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "account_id")
    private UUID accountId;

    @Column(name = "contact_id")
    private UUID contactId;

    @Column(name = "subject", nullable = false, length = 200)
    private String subject;

    @Column(name = "description", length = 2000)
    private String description;

    @Column(name = "category", length = 50)
    private String category;

    @Enumerated(EnumType.STRING)
    @Column(name = "priority", nullable = false, length = 20)
    private TicketPriority priority;

    @Column(name = "assigned_to", length = 100)
    private String assignedTo;

    @Column(name = "opened_at", nullable = false)
    private OffsetDateTime openedAt;

    @Column(name = "due_at", nullable = false)
    private OffsetDateTime dueAt;

    @Column(name = "resolved_at")
    private OffsetDateTime resolvedAt;

    @Column(name = "resolution", length = 1000)
    private String resolution;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private TicketStatus status = TicketStatus.Open;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("writtenAt")
    private List<TicketComment> comments = new ArrayList<>();

    protected Ticket() { }

    /** Whose it is; both may be null. */
    public record From(UUID accountId, UUID contactId) { }

    public static Ticket create(String number, From from, String subject, String description, String category, TicketPriority priority, String assignedTo, int resolveHours) {
        var ticket = new Ticket();
        ticket.number = number;
        ticket.accountId = from.accountId();
        ticket.contactId = from.contactId();
        ticket.subject = CrmErrors.text(subject, 200);
        ticket.description = CrmErrors.optional(description, 2000);
        ticket.category = CrmErrors.optional(category, 50);
        ticket.priority = priority;
        ticket.assignedTo = CrmErrors.optional(assignedTo, 100);
        ticket.status = ticket.workStatus();
        ticket.openedAt = OffsetDateTime.now(ZoneOffset.UTC);
        ticket.dueAt = ticket.openedAt.plusHours(resolveHours);
        return ticket;
    }

    private TicketStatus workStatus() { return assignedTo == null ? TicketStatus.Open : TicketStatus.InProgress; }

    public void assign(String assignee) {
        check(isOpen(), TicketStatus.InProgress);
        assignedTo = CrmErrors.text(assignee, 100);
        status = TicketStatus.InProgress;
    }

    public void addComment(String body, boolean isInternal) {
        check(status != TicketStatus.Closed, status);
        comments.add(new TicketComment(this, CrmErrors.text(body, 2000), isInternal));
    }

    public void resolve(String resolution) {
        check(isOpen(), TicketStatus.Resolved);
        this.resolution = CrmErrors.text(resolution, 1000);
        status = TicketStatus.Resolved;
        resolvedAt = OffsetDateTime.now(ZoneOffset.UTC);
    }

    /** The customer says it is not fixed: back to work, the resolve-by time stays. */
    public void reopen(String reason) {
        check(status == TicketStatus.Resolved, TicketStatus.InProgress);
        comments.add(new TicketComment(this, "Reopened: " + CrmErrors.text(reason, 2000), false));
        status = workStatus();
        resolvedAt = null;
        resolution = null;
    }

    public void close() {
        check(status == TicketStatus.Resolved, TicketStatus.Closed);
        status = TicketStatus.Closed;
    }

    private void check(boolean allowed, TicketStatus to) {
        if (!allowed) {
            throw CrmErrors.ticketStatusInvalid(number, status, to).toException();
        }
    }

    public boolean isOpen() { return status == TicketStatus.Open || status == TicketStatus.InProgress; }

    public boolean isOverdue(OffsetDateTime now) { return (resolvedAt == null ? now : resolvedAt).isAfter(dueAt); }

    public List<TicketComment> getComments() { return comments; }

    public String getNumber() { return number; }

    public UUID getAccountId() { return accountId; }

    public UUID getContactId() { return contactId; }

    public String getSubject() { return subject; }

    public String getDescription() { return description; }

    public String getCategory() { return category; }

    public TicketPriority getPriority() { return priority; }

    public String getAssignedTo() { return assignedTo; }

    public OffsetDateTime getOpenedAt() { return openedAt; }

    public OffsetDateTime getDueAt() { return dueAt; }

    public OffsetDateTime getResolvedAt() { return resolvedAt; }

    public String getResolution() { return resolution; }

    public TicketStatus getStatus() { return status; }
}
