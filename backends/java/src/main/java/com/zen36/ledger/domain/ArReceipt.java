package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/** Money received from a customer; allocations settle invoices, any rest stays as credit. Maker-checker ("fin.ar_receipt"); posts when Approved. */
@Entity
@Table(name = "ar_receipts", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class ArReceipt extends ApprovableEntity implements CreditSource {

    public static final String RECORD_TYPE = "fin.ar_receipt";

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "customer_id", nullable = false)
    private UUID customerId;

    @Column(name = "customer_code", nullable = false, length = 20)
    private String customerCode;

    @Column(name = "receipt_date", nullable = false)
    private LocalDate receiptDate;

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
    private List<ArReceiptAllocation> allocations = new ArrayList<>();

    protected ArReceipt() { }

    public static ArReceipt create(String number, Customer customer, LocalDate receiptDate, BigDecimal amount, int currencyDecimals, String bankAccountCode,
                                   String reference, List<Settlement.Allocation> allocations) {
        if (!customer.isActive()) {
            throw LedgerErrors.customerInactive(customer.getCode()).toException();
        }
        if (amount.signum() <= 0 || !Rules.fits(amount, currencyDecimals)) {
            throw LedgerErrors.currencyAmountInvalid(customer.getCurrencyCode(), currencyDecimals).toException();
        }
        if (Rules.blank(bankAccountCode)) {
            throw LedgerErrors.RECEIPT_BANK_REQUIRED.toException();
        }
        Settlement.check(allocations, amount, currencyDecimals);
        var receipt = new ArReceipt();
        receipt.number = number;
        receipt.customerId = customer.getId();
        receipt.customerCode = customer.getCode();
        receipt.receiptDate = receiptDate;
        receipt.currencyCode = customer.getCurrencyCode();
        receipt.amount = amount;
        receipt.bankAccountCode = bankAccountCode.trim();
        receipt.reference = Rules.clean(reference);
        allocations.forEach(a -> receipt.allocations.add(new ArReceiptAllocation(receipt, a.documentId(), a.amount())));
        return receipt;
    }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits. flush: the old rows must go before the new ones. */
    public void correct(ArReceipt copy, Runnable flush) {
        checkCanCorrect();
        allocations.clear();
        flush.run();
        customerId = copy.customerId;
        customerCode = copy.customerCode;
        receiptDate = copy.receiptDate;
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
    public UUID partyId() { return customerId; }

    @Override
    public String partyCode() { return customerCode; }

    @Override
    public LocalDate date() { return receiptDate; }

    @Override
    public BigDecimal available() { return isPosted() ? unallocated() : BigDecimal.ZERO; }

    @Override
    public void useCredit(BigDecimal used) {
        checkCredit(used);
        creditUsed = creditUsed.add(used);
    }

    public void markPosted(UUID journal, BigDecimal rate, LocalDate dateOfRate) {
        if (!isApproved() || isPosted()) {
            throw LedgerErrors.receiptNotPostable(number).toException();
        }
        journalId = journal;
        exchangeRate = rate;
        rateDate = dateOfRate;
    }

    public boolean isPosted() { return journalId != null; }

    public BigDecimal unallocated() { return amount.subtract(Rules.sum(allocations, ArReceiptAllocation::getAmount)).subtract(creditUsed); }

    public String getNumber() { return number; }
    public UUID getCustomerId() { return customerId; }
    public String getCustomerCode() { return customerCode; }
    public LocalDate getReceiptDate() { return receiptDate; }
    public String getCurrencyCode() { return currencyCode; }
    public BigDecimal getAmount() { return amount; }
    public String getBankAccountCode() { return bankAccountCode; }
    public String getReference() { return reference; }
    public BigDecimal getExchangeRate() { return exchangeRate; }
    public LocalDate getRateDate() { return rateDate; }
    public UUID getJournalId() { return journalId; }
    public List<ArReceiptAllocation> getAllocations() { return allocations; }
}
