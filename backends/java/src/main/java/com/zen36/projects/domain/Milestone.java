package com.zen36.projects.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** A part of a fixed price, invoiced once it is reached. */
@Entity
@Table(name = "milestones", schema = "prj")
public class Milestone {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "project_id", nullable = false)
    private Project parent;

    @Column(name = "sequence", nullable = false)
    private int sequence;

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "due_date", nullable = false)
    private LocalDate dueDate;

    @Column(name = "amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal amount = BigDecimal.ZERO;

    @Convert(converter = MilestoneStatus.Column.class)
    @Column(name = "status", nullable = false)
    private MilestoneStatus status = MilestoneStatus.Pending;

    @Column(name = "reached_on")
    private LocalDate reachedOn;

    @Column(name = "invoice_number", length = 30)
    private String invoiceNumber;

    protected Milestone() { }

    Milestone(Project parent, int sequence) {
        this.parent = parent;
        this.sequence = sequence;
    }

    void change(String name, LocalDate dueDate, BigDecimal amount) {
        this.name = name;
        this.dueDate = dueDate;
        this.amount = amount;
    }

    public void reach(LocalDate on) {
        if (status != MilestoneStatus.Pending) {
            throw PrjErrors.rule("milestone_state", "Milestone " + sequence + " is " + status + ".").toException();
        }
        status = MilestoneStatus.Reached;
        reachedOn = on;
    }

    /** Its invoice was rejected: it can be billed again. */
    public void free() {
        status = MilestoneStatus.Reached;
        invoiceNumber = null;
    }

    public void invoiced(String number) {
        status = MilestoneStatus.Invoiced;
        invoiceNumber = number;
    }

    public UUID getId() { return id; }

    public Project getParent() { return parent; }

    public int getSequence() { return sequence; }

    public String getName() { return name; }

    public LocalDate getDueDate() { return dueDate; }

    public BigDecimal getAmount() { return amount; }

    public MilestoneStatus getStatus() { return status; }

    public LocalDate getReachedOn() { return reachedOn; }

    public String getInvoiceNumber() { return invoiceNumber; }
}
