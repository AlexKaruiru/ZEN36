package com.zen36.healthcare.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;

/** An invoice raised in receivables when the visit was billed: the patient's share, or the payer's share (a claim). */
@Entity
@Table(name = "visit_invoices", schema = "hms")
public class VisitInvoice extends AuditableEntity {

    @Column(name = "visit_id", nullable = false)
    private UUID visitId;

    @Convert(converter = BillParty.Column.class)
    @Column(name = "party", nullable = false)
    private BillParty party;

    @Column(name = "payer_code", nullable = false, length = 20)
    private String payerCode;

    @Column(name = "invoice_number", nullable = false, length = 30)
    private String invoiceNumber;

    @Column(name = "amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal amount = BigDecimal.ZERO;

    @Column(name = "billed_on", nullable = false)
    private LocalDate billedOn;

    @Convert(converter = ClaimStatus.Column.class)
    @Column(name = "claim_status", nullable = false)
    private ClaimStatus claimStatus;

    @Column(name = "claim_batch", length = 50)
    private String claimBatch;

    @Column(name = "submitted_on")
    private LocalDate submittedOn;

    /** Set when what it billed was freed because finance rejected it; it then no longer counts. */
    @Column(name = "rejected_on")
    private LocalDate rejectedOn;

    protected VisitInvoice() { }

    public VisitInvoice(UUID visitId, BillParty party, String payerCode, String invoiceNumber, BigDecimal amount, LocalDate billedOn) {
        this.visitId = visitId;
        this.party = party;
        this.payerCode = payerCode;
        this.invoiceNumber = invoiceNumber;
        this.amount = amount;
        this.billedOn = billedOn;
        this.claimStatus = party == BillParty.Payer ? ClaimStatus.Pending : ClaimStatus.NotAClaim;
    }

    public void submit(String batch, LocalDate on) {
        claimStatus = ClaimStatus.Submitted;
        claimBatch = batch;
        submittedOn = on;
    }

    public LocalDate getRejectedOn() { return rejectedOn; }

    public void reject(LocalDate on) { rejectedOn = on; }

    public UUID getVisitId() { return visitId; }

    public BillParty getParty() { return party; }

    public String getPayerCode() { return payerCode; }

    public String getInvoiceNumber() { return invoiceNumber; }

    public BigDecimal getAmount() { return amount; }

    public LocalDate getBilledOn() { return billedOn; }

    public ClaimStatus getClaimStatus() { return claimStatus; }

    public String getClaimBatch() { return claimBatch; }

    public LocalDate getSubmittedOn() { return submittedOn; }
}
