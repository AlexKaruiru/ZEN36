package com.zen36.ledger.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.util.UUID;

/** A line of a posting rule; it lives and dies with its rule. */
@Entity
@Table(name = "posting_rule_lines", schema = "ledger")
public class PostingRuleLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "posting_rule_id", nullable = false)
    private PostingRule parent;

    @Column(name = "line_no", nullable = false)
    private int lineNo;

    @Enumerated(EnumType.STRING)
    @Column(name = "side", nullable = false, length = 10)
    private PostingRule.Side side;

    @Column(name = "account_code", nullable = false, length = 20)
    private String accountCode;

    @Column(name = "amount_key", nullable = false, length = 30)
    private String amountKey;

    @Column(name = "memo", length = 200)
    private String memo;

    protected PostingRuleLine() { }

    PostingRuleLine(PostingRule rule, int lineNo, PostingRule.LineSpec spec) {
        this.parent = rule;
        this.lineNo = lineNo;
        this.side = spec.side();
        this.accountCode = spec.accountCode().trim();
        this.amountKey = spec.amountKey();
        this.memo = Rules.clean(spec.memo());
    }

    public int getLineNo() { return lineNo; }
    public PostingRule.Side getSide() { return side; }
    public String getAccountCode() { return accountCode; }
    public String getAmountKey() { return amountKey; }
    public String getMemo() { return memo; }
}
