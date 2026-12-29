package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.clean;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.UUID;

/** One fee invoice of a student for a term. The first carries the grade's fees, later ones (sequence 2, 3 ...) only what the student came to owe since: became a boarder, took
 * transport. */
@Entity
@Table(name = "fee_billings", schema = "edu")
public class FeeBilling extends AuditableEntity {

    @Column(name = "term_id", nullable = false)
    private UUID termId;

    @Column(name = "student_id", nullable = false)
    private UUID studentId;

    @Column(name = "sequence", nullable = false)
    private int sequence;

    /** Empty when bursaries covered every line (nothing to invoice). */
    @Column(name = "invoice_number", nullable = false, length = 30)
    private String invoiceNumber;

    @Column(name = "amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal amount = BigDecimal.ZERO;

    /** Bursaries taken off this invoice, of which FixedDiscount from fixed-amount bursaries. */
    @Column(name = "discount", nullable = false, precision = 19, scale = 2)
    private BigDecimal discount = BigDecimal.ZERO;

    @Column(name = "fixed_discount", nullable = false, precision = 19, scale = 2)
    private BigDecimal fixedDiscount = BigDecimal.ZERO;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("id")
    private List<FeeBillingItem> items = new ArrayList<>();

    protected FeeBilling() { }

    /** invoiceNumber: empty when bursaries covered everything. */
    public FeeBilling(UUID termId, UUID studentId, int sequence, String invoiceNumber, BigDecimal amount, FeeCalculator.Fees fees) {
        this.termId = termId;
        this.studentId = studentId;
        this.sequence = sequence;
        this.invoiceNumber = invoiceNumber;
        this.amount = amount;
        this.discount = fees.discount();
        this.fixedDiscount = fees.fixedDiscount();
        fees.lines().forEach(l -> items.add(new FeeBillingItem(this, l)));
    }

    /** Null when bursaries covered everything. */
    public String invoice() { return clean(invoiceNumber); }

    public List<FeeBillingItem> getItems() { return Collections.unmodifiableList(items); }

    public UUID getTermId() { return termId; }

    public UUID getStudentId() { return studentId; }

    public int getSequence() { return sequence; }

    public String getInvoiceNumber() { return invoiceNumber; }

    public BigDecimal getAmount() { return amount; }

    public BigDecimal getDiscount() { return discount; }

    public BigDecimal getFixedDiscount() { return fixedDiscount; }
}
