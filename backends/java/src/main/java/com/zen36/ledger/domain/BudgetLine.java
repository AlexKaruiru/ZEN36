package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One account's amount for one month (0 = the first); zero months are not stored. */
@Entity
@Table(name = "budget_lines", schema = "ledger")
public class BudgetLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "budget_id", nullable = false)
    private Budget parent;

    @Column(name = "account_code", nullable = false, length = 20)
    private String accountCode;

    @Column(name = "month_index", nullable = false)
    private int monthIndex;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount;

    protected BudgetLine() { }

    BudgetLine(Budget budget, String accountCode, int monthIndex, BigDecimal amount) {
        this.parent = budget;
        this.accountCode = accountCode;
        this.monthIndex = monthIndex;
        this.amount = amount;
    }

    public String getAccountCode() { return accountCode; }
    public int getMonthIndex() { return monthIndex; }
    public BigDecimal getAmount() { return amount; }
}
