package com.zen36.banking.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.fits;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Locale;
import java.util.UUID;

/** A core banking system's GL totals for one business day, posted to the ERP ledger through the account map. */
@Entity
@Table(name = "gl_batches", schema = "bnk")
public class CoreGlBatch extends AuditableEntity {

    private static final int MOST_LINES = 5000;

    @Column(name = "business_date", nullable = false)
    private LocalDate businessDate;

    @Convert(converter = GlBatchStatus.Column.class)
    @Column(name = "status", nullable = false)
    private GlBatchStatus status = GlBatchStatus.Imported;

    @Column(name = "journal_number")
    private Long journalNumber;

    @Column(name = "journal_id")
    private UUID journalId;

    @Column(name = "posted_by", length = 100)
    private String postedBy;

    @OneToMany(mappedBy = "parent", cascade = {CascadeType.PERSIST, CascadeType.REMOVE})
    @OrderBy("coreAccount")
    private List<CoreGlLine> lines = new ArrayList<>();

    protected CoreGlBatch() { }

    /** One account of the core with its totals. */
    public record Total(String account, String name, BigDecimal debit, BigDecimal credit) { }

    public CoreGlBatch(LocalDate date, List<Total> totals) {
        if (totals.isEmpty() || totals.size() > MOST_LINES) {
            throw BnkErrors.invalid("1 to 5000 lines are required.").toException();
        }
        businessDate = date;
        for (var t : totals) {
            var account = BnkErrors.codeOf(t.account(), 40, "Core account");
            if (t.debit().signum() < 0 || t.credit().signum() < 0 || !fits(t.debit(), 2) || !fits(t.credit(), 2) || t.debit().add(t.credit()).signum() == 0) {
                throw BnkErrors.invalid("Core account " + account + ": debit and credit in cents, not negative, not both zero.").toException();
            }
            lines.add(new CoreGlLine(this, account, clean(t.name()), t.debit(), t.credit()));
        }
        if (debit().compareTo(credit()) != 0) {
            throw BnkErrors.rule("unbalanced", String.format(Locale.ROOT, "Debits %,.2f and credits %,.2f differ.", debit(), credit())).toException();
        }
    }

    public final BigDecimal debit() { return lines.stream().map(CoreGlLine::getDebit).reduce(BigDecimal.ZERO, BigDecimal::add); }

    public final BigDecimal credit() { return lines.stream().map(CoreGlLine::getCredit).reduce(BigDecimal.ZERO, BigDecimal::add); }

    public void posted(UUID journal, long number, String by) {
        status = GlBatchStatus.Posted;
        journalId = journal;
        journalNumber = number;
        postedBy = by;
    }

    public List<CoreGlLine> getLines() { return lines; }

    public LocalDate getBusinessDate() { return businessDate; }

    public GlBatchStatus getStatus() { return status; }

    public Long getJournalNumber() { return journalNumber; }

    public UUID getJournalId() { return journalId; }

    public String getPostedBy() { return postedBy; }
}
