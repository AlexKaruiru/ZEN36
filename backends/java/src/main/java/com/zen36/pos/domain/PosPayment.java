package com.zen36.pos.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One way a receipt was paid. */
@Entity
@Table(name = "sale_payments", schema = "pos")
public class PosPayment {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "sale_id", nullable = false)
    private PosSale parent;

    @Column(name = "method_code", nullable = false, length = 20)
    private String methodCode;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 20)
    private PaymentKind kind;

    /** Null for cash (the till's cash account). */
    @Column(name = "account_code", length = 20)
    private String accountCode;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount = BigDecimal.ZERO;

    /** Card approval code, mobile money transaction id, voucher number. */
    @Column(name = "reference", length = 100)
    private String reference;

    protected PosPayment() { }

    public PosPayment(PaymentMethod method, BigDecimal amount, String reference) {
        if (longer(clean(reference), 100)) {
            throw PosErrors.TEXT_INVALID.toException();
        }
        if (amount.signum() <= 0 || !PosErrors.isMoney(amount)) {
            throw PosErrors.AMOUNT_INVALID.toException();
        }
        methodCode = method.getCode();
        kind = method.getKind();
        accountCode = method.getAccountCode();
        this.amount = amount;
        this.reference = clean(reference);
    }

    PosPayment of(PosSale sale) {
        parent = sale;
        return this;
    }

    public UUID getId() { return id; }

    public String getMethodCode() { return methodCode; }

    public PaymentKind getKind() { return kind; }

    public String getAccountCode() { return accountCode; }

    public BigDecimal getAmount() { return amount; }

    public String getReference() { return reference; }
}
