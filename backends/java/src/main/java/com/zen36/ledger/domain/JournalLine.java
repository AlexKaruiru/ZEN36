package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.JoinColumn;
import jakarta.persistence.ManyToOne;
import jakarta.persistence.Table;
import java.math.BigDecimal;
import java.util.UUID;

@Entity
@Table(name = "journal_lines", schema = "ledger")
public class JournalLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false)
    @JoinColumn(name = "journal_entry_id", nullable = false)
    private JournalEntry journalEntry;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Column(name = "account_id", nullable = false)
    private UUID accountId;

    @Column(name = "account_code", nullable = false, length = 20)
    private String accountCode;

    @Column(name = "debit", nullable = false, precision = 19, scale = 4)
    private BigDecimal debit;

    @Column(name = "credit", nullable = false, precision = 19, scale = 4)
    private BigDecimal credit;

    @Column(name = "memo", length = 500)
    private String memo;

    protected JournalLine() { }

    JournalLine(JournalEntry entry, int lineNo, UUID accountId, String accountCode, BigDecimal debit, BigDecimal credit, String memo) {
        this.journalEntry = entry;
        this.lineNo = lineNo;
        this.accountId = accountId;
        this.accountCode = accountCode;
        this.debit = debit;
        this.credit = credit;
        this.memo = memo;
    }

    public UUID getAccountId() { return accountId; }

    public String getAccountCode() { return accountCode; }

    public BigDecimal getDebit() { return debit; }

    public BigDecimal getCredit() { return credit; }

    public String getMemo() { return memo; }
}
