package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.time.temporal.ChronoUnit;
import java.util.List;
import java.util.Map;
import java.util.UUID;

/** One line of the bank's own statement (in positive, out negative), matched to at most one journal line with the same signed amount. */
@Entity
@Table(name = "bank_statement_lines", schema = "ledger")
public class BankStatementLine extends AuditableEntity {

    /** A journal line on a bank's GL account (signed: debit minus credit). matched: to a statement line dated after the reconciliation day, so still open on that day. */
    public record BookLine(UUID journalLineId, long journalNumber, LocalDate entryDate, String description, BigDecimal amount, boolean matched) { }

    @Column(name = "bank_account_id", nullable = false)
    private UUID bankAccountId;

    @Column(name = "line_date", nullable = false)
    private LocalDate lineDate;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "reference", length = 50)
    private String reference;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    @Column(name = "matched_journal_line_id")
    private UUID matchedJournalLineId;

    protected BankStatementLine() { }

    public static BankStatementLine create(BankAccount bank, LocalDate lineDate, String description, String reference, BigDecimal amount, int currencyDecimals) {
        if (amount.signum() == 0 || !Rules.fits(amount, currencyDecimals)) {
            throw LedgerErrors.STATEMENT_AMOUNT_INVALID.toException();
        }
        if (Rules.blank(description)) {
            throw LedgerErrors.STATEMENT_DESCRIPTION_REQUIRED.toException();
        }
        var line = new BankStatementLine();
        line.bankAccountId = bank.getId();
        line.lineDate = lineDate;
        line.description = description.trim();
        line.reference = Rules.clean(reference);
        line.amount = amount;
        return line;
    }

    public boolean isMatched() { return matchedJournalLineId != null; }

    public void match(BookLine book) {
        if (isMatched()) {
            throw LedgerErrors.STATEMENT_LINE_ALREADY_MATCHED.toException();
        }
        if (book.amount().compareTo(amount) != 0) {
            throw LedgerErrors.matchAmountDiffers(amount, book.amount()).toException();
        }
        matchedJournalLineId = book.journalLineId();
    }

    public void unmatch() {
        if (!isMatched()) {
            throw LedgerErrors.STATEMENT_LINE_NOT_MATCHED.toException();
        }
        matchedJournalLineId = null;
    }

    /**
     * Auto-match: same signed amount, dated within 3 days, and only when exactly one candidate fits each way (never a guess
     * between two). Matches the lines and returns how many.
     */
    public static int autoMatch(List<BankStatementLine> statement, List<BookLine> books) {
        var open = statement.stream().filter(s -> !s.isMatched()).toList();
        var pairs = new java.util.LinkedHashMap<BankStatementLine, BookLine>();
        for (var s : open) {
            var candidates = books.stream().filter(b -> fits(s, b)).toList();
            if (candidates.size() == 1 && open.stream().filter(o -> fits(o, candidates.getFirst())).count() == 1) {
                pairs.put(s, candidates.getFirst());
            }
        }
        pairs.forEach(BankStatementLine::match);
        return pairs.size();
    }

    private static boolean fits(BankStatementLine s, BookLine b) {
        return s.amount.compareTo(b.amount()) == 0 && Math.abs(ChronoUnit.DAYS.between(s.lineDate, b.entryDate())) <= 3;
    }

    public UUID getBankAccountId() { return bankAccountId; }
    public LocalDate getLineDate() { return lineDate; }
    public String getDescription() { return description; }
    public String getReference() { return reference; }
    public BigDecimal getAmount() { return amount; }
    public UUID getMatchedJournalLineId() { return matchedJournalLineId; }
}
