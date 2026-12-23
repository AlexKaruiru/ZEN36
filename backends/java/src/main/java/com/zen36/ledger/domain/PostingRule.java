package com.zen36.ledger.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import org.hibernate.annotations.SQLRestriction;

/** Maps named amounts (net, tax, gross) to accounts and sides, so modules never pick accounts. Posts only when Approved; any edit needs approval again. */
@Entity
@Table(name = "posting_rules", schema = "ledger")
@SQLRestriction("is_deleted = false")
public class PostingRule extends ApprovableEntity {

    public static final String RECORD_TYPE = "fin.posting_rule";

    public enum Side { Debit, Credit }

    public record LineSpec(Side side, String accountCode, String amountKey, String memo) { }

    public record OutputLine(String accountCode, BigDecimal debit, BigDecimal credit, String memo) { }

    @Column(name = "code", nullable = false, length = 50)
    private String code;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    @OrderBy("lineNo")
    private List<PostingRuleLine> lines = new ArrayList<>();

    protected PostingRule() { }

    public static PostingRule create(String code, String description, List<LineSpec> lines) {
        var normalized = code == null ? "" : code.trim().toLowerCase();
        if (normalized.length() > 50 || !normalized.matches("[a-z][a-z0-9_]*(\\.[a-z0-9_]+)*")) {
            throw LedgerErrors.RULE_CODE_INVALID.toException();
        }
        var rule = new PostingRule();
        rule.code = normalized;
        rule.setContent(description, lines, () -> { });
        return rule;
    }

    /** Replaces description and lines. flush: the old lines must go before new ones with the same number. */
    public void update(String newDescription, List<LineSpec> specs, Runnable flush) {
        setContent(newDescription, specs, flush);
        markEdited();
    }

    /** Turns named amounts into journal lines. Zero amounts skip their line; unknown, missing or negative ones fail. */
    public List<OutputLine> apply(Map<String, BigDecimal> amounts) {
        if (!isApproved()) {
            throw LedgerErrors.ruleNotApproved(code, getStatus()).toException();
        }
        amounts.keySet().stream().filter(k -> lines.stream().noneMatch(l -> l.getAmountKey().equals(k))).findFirst().ifPresent(k -> {
            throw LedgerErrors.ruleAmountUnknown(code, k).toException();
        });
        var output = new ArrayList<OutputLine>();
        for (var line : lines) {
            var amount = amounts.get(line.getAmountKey());
            if (amount == null) {
                throw LedgerErrors.ruleAmountMissing(code, line.getAmountKey()).toException();
            }
            if (amount.signum() < 0) {
                throw LedgerErrors.ruleAmountNegative(line.getAmountKey()).toException();
            }
            if (amount.signum() > 0) {
                var debit = line.getSide() == Side.Debit;
                output.add(new OutputLine(line.getAccountCode(), debit ? amount : BigDecimal.ZERO, debit ? BigDecimal.ZERO : amount, line.getMemo()));
            }
        }
        return output;
    }

    private void setContent(String newDescription, List<LineSpec> specs, Runnable flush) {
        if (Rules.blank(newDescription)) {
            throw LedgerErrors.RULE_DESCRIPTION_REQUIRED.toException();
        }
        if (specs.size() < 2 || specs.stream().allMatch(l -> l.side() == Side.Debit) || specs.stream().allMatch(l -> l.side() == Side.Credit)) {
            throw LedgerErrors.RULE_NEEDS_BOTH_SIDES.toException();
        }
        for (var i = 0; i < specs.size(); i++) {
            var key = specs.get(i).amountKey();
            if (key == null || !key.matches("[a-z][a-z0-9_]{0,29}") || Rules.blank(specs.get(i).accountCode())) {
                throw LedgerErrors.ruleLineInvalid(i + 1).toException();
            }
        }
        if (!lines.isEmpty()) {
            lines.clear();
            flush.run();
        }
        description = newDescription.trim();
        for (var i = 0; i < specs.size(); i++) {
            lines.add(new PostingRuleLine(this, i + 1, specs.get(i)));
        }
    }

    public String getCode() { return code; }
    public String getDescription() { return description; }
    public List<PostingRuleLine> getLines() { return lines; }
}
