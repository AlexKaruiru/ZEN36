package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** The part of a receipt that settles one invoice. */
@Entity
@Table(name = "ar_receipt_allocations", schema = "ledger")
public class ArReceiptAllocation {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ar_receipt_id", nullable = false)
    private ArReceipt parent;

    @Column(name = "ar_invoice_id", nullable = false)
    private UUID arInvoiceId;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    protected ArReceiptAllocation() { }

    ArReceiptAllocation(ArReceipt receipt, UUID invoiceId, BigDecimal amount) {
        this.parent = receipt;
        this.arInvoiceId = invoiceId;
        this.amount = amount;
    }

    /** Moved from a checked copy to the record that is corrected. */
    ArReceiptAllocation of(ArReceipt other) {
        parent = other;
        return this;
    }

    public UUID getArInvoiceId() { return arInvoiceId; }
    public BigDecimal getAmount() { return amount; }
}
