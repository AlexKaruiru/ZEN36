package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** The part of a payment that settles one bill. */
@Entity
@Table(name = "ap_payment_allocations", schema = "ledger")
public class ApPaymentAllocation {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "ap_payment_id", nullable = false)
    private ApPayment parent;

    @Column(name = "ap_bill_id", nullable = false)
    private UUID apBillId;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    protected ApPaymentAllocation() { }

    ApPaymentAllocation(ApPayment payment, UUID billId, BigDecimal amount) {
        this.parent = payment;
        this.apBillId = billId;
        this.amount = amount;
    }

    /** Moved from a checked copy to the record that is corrected. */
    ApPaymentAllocation of(ApPayment other) {
        parent = other;
        return this;
    }

    public UUID getApBillId() { return apBillId; }
    public BigDecimal getAmount() { return amount; }
}
