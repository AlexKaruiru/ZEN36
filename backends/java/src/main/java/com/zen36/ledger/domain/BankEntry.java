package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/** A cash-book entry on one bank account: other money in or out, or a transfer. Maker-checker ("fin.bank_entry"); posts when Approved. */
@Entity
@Table(name = "bank_entries", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class BankEntry extends ApprovableEntity {

    public static final String RECORD_TYPE = "fin.bank_entry";

    /** Receipt: Dr bank, Cr counter. Payment: Dr counter, Cr bank. Transfer: Dr the other bank, Cr this bank. */
    public enum Kind { Receipt, Payment, Transfer }

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "bank_account_id", nullable = false)
    private UUID bankAccountId;

    @Column(name = "bank_account_code", nullable = false, length = 20)
    private String bankAccountCode;

    @Enumerated(EnumType.STRING)
    @Column(name = "kind", nullable = false, length = 10)
    private Kind kind;

    @Column(name = "entry_date", nullable = false)
    private LocalDate entryDate;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Column(name = "counter_account_code", nullable = false, length = 20)
    private String counterAccountCode;

    @Column(name = "to_bank_account_code", length = 20)
    private String toBankAccountCode;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "journal_id")
    private UUID journalId;

    protected BankEntry() { }

    public static BankEntry create(String number, BankAccount bank, Kind kind, LocalDate entryDate, BigDecimal amount, int currencyDecimals,
                                   String counterAccountCode, BankAccount toBank, String description, String reference) {
        if (!bank.isActive()) {
            throw LedgerErrors.bankInactive(bank.getCode()).toException();
        }
        if (amount.signum() <= 0 || !Rules.fits(amount, currencyDecimals)) {
            throw LedgerErrors.currencyAmountInvalid(bank.getCurrencyCode(), currencyDecimals).toException();
        }
        if (Rules.blank(description)) {
            throw LedgerErrors.BANK_ENTRY_DESCRIPTION_REQUIRED.toException();
        }
        var entry = new BankEntry();
        if (kind == Kind.Transfer) {
            if (toBank == null) {
                throw LedgerErrors.TRANSFER_NEEDS_TARGET_BANK.toException();
            }
            if (toBank.getId().equals(bank.getId()) || toBank.getGlAccountCode().equals(bank.getGlAccountCode())) {
                throw LedgerErrors.TRANSFER_SAME_BANK.toException();
            }
            if (!toBank.isActive()) {
                throw LedgerErrors.bankInactive(toBank.getCode()).toException();
            }
            if (!toBank.getCurrencyCode().equals(bank.getCurrencyCode())) {
                throw LedgerErrors.TRANSFER_CURRENCY_MISMATCH.toException();
            }
            entry.counterAccountCode = toBank.getGlAccountCode();
            entry.toBankAccountCode = toBank.getCode();
        } else {
            if (Rules.blank(counterAccountCode)) {
                throw LedgerErrors.BANK_ENTRY_COUNTER_REQUIRED.toException();
            }
            if (counterAccountCode.trim().equals(bank.getGlAccountCode())) {
                throw LedgerErrors.TRANSFER_SAME_BANK.toException();
            }
            entry.counterAccountCode = counterAccountCode.trim();
        }
        entry.number = number;
        entry.bankAccountId = bank.getId();
        entry.bankAccountCode = bank.getCode();
        entry.kind = kind;
        entry.entryDate = entryDate;
        entry.amount = amount;
        entry.description = description.trim();
        entry.reference = Rules.clean(reference);
        return entry;
    }

    /** Takes over everything but the number from a freshly checked copy, while this one still waits for approval. */
    public void correct(BankEntry copy) {
        checkCanCorrect();
        bankAccountId = copy.bankAccountId;
        bankAccountCode = copy.bankAccountCode;
        kind = copy.kind;
        entryDate = copy.entryDate;
        amount = copy.amount;
        counterAccountCode = copy.counterAccountCode;
        toBankAccountCode = copy.toBankAccountCode;
        description = copy.description;
        reference = copy.reference;
        markEdited();
    }

    public void markPosted(UUID journal) {
        if (!isApproved() || isPosted()) {
            throw LedgerErrors.bankEntryNotPostable(number).toException();
        }
        journalId = journal;
    }

    public boolean isPosted() { return journalId != null; }

    public String getNumber() { return number; }
    public UUID getBankAccountId() { return bankAccountId; }
    public String getBankAccountCode() { return bankAccountCode; }
    public Kind getKind() { return kind; }
    public LocalDate getEntryDate() { return entryDate; }
    public BigDecimal getAmount() { return amount; }
    public String getCounterAccountCode() { return counterAccountCode; }
    public String getToBankAccountCode() { return toBankAccountCode; }
    public String getDescription() { return description; }
    public String getReference() { return reference; }
    public UUID getJournalId() { return journalId; }
}
