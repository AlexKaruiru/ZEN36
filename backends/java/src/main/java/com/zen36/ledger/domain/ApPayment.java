package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/** Money paid to a supplier; allocations settle bills, any rest is an advance. Maker-checker ("fin.ap_payment"); posts when Approved. */
@Entity
@Table(name = "ap_payments", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class ApPayment extends ApprovableEntity implements CreditSource {

    public static final String RECORD_TYPE = "fin.ap_payment";

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "supplier_id", nullable = false)
    private UUID supplierId;

    @Column(name = "supplier_code", nullable = false, length = 20)
    private String supplierCode;

    @Column(name = "payment_date", nullable = false)
    private LocalDate paymentDate;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Column(name = "bank_account_code", nullable = false, length = 20)
    private String bankAccountCode;

    @Column(name = "reference", length = 50)
    private String reference;

    /** What was left over and used or refunded since (see {@link CreditUse}). */
    @Column(name = "credit_used", nullable = false, precision = 19, scale = 4)
    private BigDecimal creditUsed = BigDecimal.ZERO;

    @Column(name = "exchange_rate", precision = 18, scale = 8)
    private BigDecimal exchangeRate;

    @Column(name = "rate_date")
    private LocalDate rateDate;

    @Column(name = "journal_id")
    private UUID journalId;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("id")
    private List<ApPaymentAllocation> allocations = new ArrayList<>();

    protected ApPayment() { }

    public static ApPayment create(String number, Supplier supplier, LocalDate paymentDate, BigDecimal amount, int currencyDecimals, String bankAccountCode,
                                   String reference, List<Settlement.Allocation> allocations) {
        if (!supplier.isActive()) {
            throw LedgerErrors.supplierInactive(supplier.getCode()).toException();
        }
        if (amount.signum() <= 0 || !Rules.fits(amount, currencyDecimals)) {
            throw LedgerErrors.currencyAmountInvalid(supplier.getCurrencyCode(), currencyDecimals).toException();
        }
        if (Rules.blank(bankAccountCode)) {
            throw LedgerErrors.PAYMENT_BANK_REQUIRED.toException();
        }
        Settlement.check(allocations, amount, currencyDecimals);
        var payment = new ApPayment();
        payment.number = number;
        payment.supplierId = supplier.getId();
        payment.supplierCode = supplier.getCode();
        payment.paymentDate = paymentDate;
        payment.currencyCode = supplier.getCurrencyCode();
        payment.amount = amount;
        payment.bankAccountCode = bankAccountCode.trim();
        payment.reference = Rules.clean(reference);
        allocations.forEach(a -> payment.allocations.add(new ApPaymentAllocation(payment, a.documentId(), a.amount())));
        return payment;
    }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits. flush: the old rows must go before the new ones. */
    public void correct(ApPayment copy, Runnable flush) {
        checkCanCorrect();
        allocations.clear();
        flush.run();
        supplierId = copy.supplierId;
        supplierCode = copy.supplierCode;
        paymentDate = copy.paymentDate;
        currencyCode = copy.currencyCode;
        amount = copy.amount;
        bankAccountCode = copy.bankAccountCode;
        reference = copy.reference;
        copy.allocations.forEach(a -> allocations.add(a.of(this)));
        markEdited();
    }

    @Override
    public Kind kind() { return Kind.Settlement; }

    @Override
    public UUID partyId() { return supplierId; }

    @Override
    public String partyCode() { return supplierCode; }

    @Override
    public LocalDate date() { return paymentDate; }

    @Override
    public BigDecimal available() { return isPosted() ? unallocated() : BigDecimal.ZERO; }

    @Override
    public void useCredit(BigDecimal used) {
        checkCredit(used);
        creditUsed = creditUsed.add(used);
    }

    public void markPosted(UUID journal, BigDecimal rate, LocalDate dateOfRate) {
        if (!isApproved() || isPosted()) {
            throw LedgerErrors.paymentNotPostable(number).toException();
        }
        journalId = journal;
        exchangeRate = rate;
        rateDate = dateOfRate;
    }

    public boolean isPosted() { return journalId != null; }

    public BigDecimal unallocated() { return amount.subtract(Rules.sum(allocations, ApPaymentAllocation::getAmount)).subtract(creditUsed); }

    public String getNumber() { return number; }
    public UUID getSupplierId() { return supplierId; }
    public String getSupplierCode() { return supplierCode; }
    public LocalDate getPaymentDate() { return paymentDate; }
    public String getCurrencyCode() { return currencyCode; }
    public BigDecimal getAmount() { return amount; }
    public String getBankAccountCode() { return bankAccountCode; }
    public String getReference() { return reference; }
    public BigDecimal getExchangeRate() { return exchangeRate; }
    public LocalDate getRateDate() { return rateDate; }
    public UUID getJournalId() { return journalId; }
    public List<ApPaymentAllocation> getAllocations() { return allocations; }
}
