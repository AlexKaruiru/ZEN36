package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.CascadeType;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.FetchType;
import jakarta.persistence.OneToMany;
import jakarta.persistence.OrderBy;
import jakarta.persistence.Table;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.UUID;

/** Same rules as JournalEntry.Post / Reverse in .NET. */
@Entity
@Table(name = "journal_entries", schema = "ledger")
public class JournalEntry extends AuditableEntity {

    public enum Status { Posted, Reversed }

    public record LineSpec(UUID accountId, String accountCode, BigDecimal debit, BigDecimal credit, String memo) { }

    @Column(name = "number", nullable = false)
    private long number;

    @Column(name = "entry_date", nullable = false)
    private LocalDate entryDate;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "description", nullable = false, length = 500)
    private String description;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private Status status;

    @Column(name = "reverses_journal_id")
    private UUID reversesJournalId;

    @Column(name = "reversed_by_journal_id")
    private UUID reversedByJournalId;

    @Column(name = "source_module", nullable = false, length = 20)
    private String sourceModule;

    @Column(name = "idempotency_key", length = 100)
    private String idempotencyKey;

    @OneToMany(mappedBy = "journalEntry", cascade = CascadeType.PERSIST, fetch = FetchType.EAGER)
    @OrderBy("lineNo")
    private List<JournalLine> lines = new ArrayList<>();

    protected JournalEntry() { }

    public static JournalEntry post(long number, LocalDate entryDate, String reference, String description, List<LineSpec> lines, String sourceModule) {
        if (lines.size() < 2) {
            throw LedgerErrors.JOURNAL_TOO_FEW_LINES.toException();
        }
        for (var i = 0; i < lines.size(); i++) {
            var l = lines.get(i);
            var oneSided = (l.debit().signum() > 0 && l.credit().signum() == 0) || (l.credit().signum() > 0 && l.debit().signum() == 0);
            if (!oneSided || l.debit().signum() < 0 || l.credit().signum() < 0 || !fourDecimals(l.debit()) || !fourDecimals(l.credit())) {
                throw LedgerErrors.lineAmountInvalid(i + 1).toException();
            }
        }
        var debit = lines.stream().map(LineSpec::debit).reduce(BigDecimal.ZERO, BigDecimal::add);
        var credit = lines.stream().map(LineSpec::credit).reduce(BigDecimal.ZERO, BigDecimal::add);
        if (debit.compareTo(credit) != 0) {
            throw LedgerErrors.journalUnbalanced(debit, credit).toException();
        }
        if (debit.signum() == 0) {
            throw LedgerErrors.JOURNAL_ZERO_TOTAL.toException();
        }
        var entry = new JournalEntry();
        entry.number = number;
        entry.entryDate = entryDate;
        entry.reference = reference == null || reference.isBlank() ? null : reference.trim();
        entry.description = description.trim();
        entry.status = Status.Posted;
        entry.sourceModule = sourceModule;
        for (var i = 0; i < lines.size(); i++) {
            var l = lines.get(i);
            entry.lines.add(new JournalLine(entry, i + 1, l.accountId(), l.accountCode(), l.debit(), l.credit(), l.memo()));
        }
        return entry;
    }

    public JournalEntry reverse(long newNumber, LocalDate date, String newDescription) {
        if (status == Status.Reversed) {
            throw LedgerErrors.JOURNAL_ALREADY_REVERSED.toException();
        }
        var mirrored = lines.stream().map(l -> new LineSpec(l.getAccountId(), l.getAccountCode(), l.getCredit(), l.getDebit(), l.getMemo())).toList();
        var reversal = post(newNumber, date, reference, newDescription == null ? "Reversal of journal " + number : newDescription, mirrored, sourceModule);
        reversal.reversesJournalId = id;
        status = Status.Reversed;
        reversedByJournalId = reversal.id;
        return reversal;
    }

    private static boolean fourDecimals(BigDecimal value) {
        return value.stripTrailingZeros().scale() <= 4;
    }

    public long getNumber() { return number; }

    public LocalDate getEntryDate() { return entryDate; }

    public String getReference() { return reference; }

    public String getDescription() { return description; }

    public Status getStatus() { return status; }

    public UUID getReversesJournalId() { return reversesJournalId; }

    public List<JournalLine> getLines() { return lines; }

    public BigDecimal totalDebit() { return lines.stream().map(JournalLine::getDebit).reduce(BigDecimal.ZERO, BigDecimal::add); }

    public BigDecimal totalCredit() { return lines.stream().map(JournalLine::getCredit).reduce(BigDecimal.ZERO, BigDecimal::add); }

    public Map<String, Object> auditValues() {
        var v = new LinkedHashMap<String, Object>();
        v.put("Id", id);
        v.put("Number", number);
        v.put("Status", status.ordinal());
        v.put("EntryDate", entryDate.toString());
        v.put("Reference", reference);
        v.put("Description", description);
        v.put("SourceModule", sourceModule);
        v.put("IdempotencyKey", idempotencyKey);
        v.put("ReversesJournalId", reversesJournalId);
        v.put("ReversedByJournalId", reversedByJournalId);
        return v;
    }

    public Map<String, Object> reversedAuditValues(boolean after) {
        var v = new LinkedHashMap<String, Object>();
        v.put("Status", after ? Status.Reversed.ordinal() : Status.Posted.ordinal());
        v.put("ReversedByJournalId", after ? reversedByJournalId : null);
        return v;
    }
}
