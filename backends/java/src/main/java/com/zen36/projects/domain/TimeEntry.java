package com.zen36.projects.domain;

import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.AuditableEntity;
import com.zen36.sharedkernel.Error;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.UUID;

/** Hours a person worked on a task on a day, at the cost and bill rates of the team when entered. */
@Entity
@Table(name = "time_entries", schema = "prj")
public class TimeEntry extends AuditableEntity {

    private static final BigDecimal QUARTERS = BigDecimal.valueOf(4);
    private static final BigDecimal DAY = BigDecimal.valueOf(24);

    @Column(name = "project_id", nullable = false)
    private UUID projectId;

    @Column(name = "task_id", nullable = false)
    private UUID taskId;

    @Column(name = "person", nullable = false, length = 100)
    private String person;

    @Column(name = "work_date", nullable = false)
    private LocalDate workDate;

    @Column(name = "hours", nullable = false, precision = 5, scale = 2)
    private BigDecimal hours = BigDecimal.ZERO;

    @Column(name = "description", nullable = false, length = 500)
    private String description;

    @Column(name = "billable", nullable = false)
    private boolean billable;

    @Column(name = "cost_rate", nullable = false, precision = 19, scale = 2)
    private BigDecimal costRate = BigDecimal.ZERO;

    @Column(name = "bill_rate", nullable = false, precision = 19, scale = 2)
    private BigDecimal billRate = BigDecimal.ZERO;

    @Convert(converter = TimeStatus.Column.class)
    @Column(name = "status", nullable = false)
    private TimeStatus status = TimeStatus.Draft;

    @Column(name = "approved_by", length = 100)
    private String approvedBy;

    @Column(name = "reject_reason", length = 300)
    private String rejectReason;

    @Column(name = "invoice_number", length = 30)
    private String invoiceNumber;

    protected TimeEntry() { }

    public static TimeEntry create(Project project, ProjectTask task, ProjectMember member, LocalDate date, BigDecimal hours, String description, boolean billable) {
        if (hours.signum() <= 0 || hours.compareTo(DAY) > 0 || !fits(hours.multiply(QUARTERS), 0) || unfit(description, 500)) {
            throw PrjErrors.invalid("Hours in quarters from 0.25 to 24 and a description (up to 500) are required.").toException();
        }
        var entry = new TimeEntry();
        entry.projectId = project.getId();
        entry.taskId = task.getId();
        entry.person = member.getUserName();
        entry.workDate = date;
        entry.hours = hours;
        entry.description = description.trim();
        entry.billable = billable && project.getBilling() == BillingMethod.TimeAndMaterials;
        entry.costRate = member.getCostRate();
        entry.billRate = member.getBillRate();
        return entry;
    }

    public BigDecimal cost() { return hours.multiply(costRate).setScale(2, RoundingMode.HALF_UP); }

    public BigDecimal value() { return billable ? hours.multiply(billRate).setScale(2, RoundingMode.HALF_UP) : BigDecimal.ZERO; }

    public void submit() { move(canEdit(), TimeStatus.Submitted); }

    public void approve(String by) {
        if (person.equalsIgnoreCase(by)) {
            throw Error.forbidden("prj.same_person", "Your own time is approved by someone else.").toException();
        }
        move(status == TimeStatus.Submitted, TimeStatus.Approved);
        approvedBy = by;
        rejectReason = null;
    }

    public void reject(String by, String reason) {
        if (unfit(reason, 300)) {
            throw PrjErrors.invalid("A reason (up to 300) is required.").toException();
        }
        move(status == TimeStatus.Submitted, TimeStatus.Rejected);
        approvedBy = by;
        rejectReason = reason.trim();
    }

    public boolean canEdit() { return status == TimeStatus.Draft || status == TimeStatus.Rejected; }

    public void invoiced(String number) { invoiceNumber = number; }

    /** Its invoice was rejected: it can be billed again. */
    public void free() { invoiceNumber = null; }

    private void move(boolean allowed, TimeStatus to) {
        if (!allowed) {
            throw PrjErrors.rule("time_state", "Time entry is " + status + ".").toException();
        }
        status = to;
    }

    public UUID getProjectId() { return projectId; }

    public UUID getTaskId() { return taskId; }

    public String getPerson() { return person; }

    public LocalDate getWorkDate() { return workDate; }

    public BigDecimal getHours() { return hours; }

    public String getDescription() { return description; }

    public boolean isBillable() { return billable; }

    public BigDecimal getCostRate() { return costRate; }

    public BigDecimal getBillRate() { return billRate; }

    public TimeStatus getStatus() { return status; }

    public String getApprovedBy() { return approvedBy; }

    public String getRejectReason() { return rejectReason; }

    public String getInvoiceNumber() { return invoiceNumber; }
}
