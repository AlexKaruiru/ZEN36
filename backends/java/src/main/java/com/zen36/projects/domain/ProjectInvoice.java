package com.zen36.projects.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** An AR invoice raised for the project; reference is "PRJ-code-sequence" so a retry finds the invoice already made. Only its rejection is noted later. */
@Entity
@Table(name = "invoices", schema = "prj")
public class ProjectInvoice {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "project_id", nullable = false)
    private UUID projectId;

    @Column(name = "sequence", nullable = false)
    private int sequence;

    @Column(name = "reference", nullable = false, length = 40)
    private String reference;

    @Convert(converter = ProjectInvoiceKind.Column.class)
    @Column(name = "kind", nullable = false)
    private ProjectInvoiceKind kind;

    @Column(name = "invoice_number", nullable = false, length = 30)
    private String invoiceNumber;

    @Column(name = "amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal amount = BigDecimal.ZERO;

    @Column(name = "invoice_date", nullable = false)
    private LocalDate invoiceDate;

    @Column(name = "up_to")
    private LocalDate upTo;

    /** Set when what it billed was freed because finance rejected it; it then no longer counts. */
    @Column(name = "rejected_on")
    private LocalDate rejectedOn;

    protected ProjectInvoice() { }

    public ProjectInvoice(UUID projectId, int sequence, String reference, ProjectInvoiceKind kind, String invoiceNumber, BigDecimal amount, LocalDate invoiceDate, LocalDate upTo) {
        this.projectId = projectId;
        this.sequence = sequence;
        this.reference = reference;
        this.kind = kind;
        this.invoiceNumber = invoiceNumber;
        this.amount = amount;
        this.invoiceDate = invoiceDate;
        this.upTo = upTo;
    }

    public LocalDate getRejectedOn() { return rejectedOn; }

    public void reject(LocalDate on) { rejectedOn = on; }

    public UUID getId() { return id; }

    public UUID getProjectId() { return projectId; }

    public int getSequence() { return sequence; }

    public String getReference() { return reference; }

    public ProjectInvoiceKind getKind() { return kind; }

    public String getInvoiceNumber() { return invoiceNumber; }

    public BigDecimal getAmount() { return amount; }

    public LocalDate getInvoiceDate() { return invoiceDate; }

    public LocalDate getUpTo() { return upTo; }
}
