package com.zen36.education.domain;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** One fee: for everybody, for boarders only, or for the students who take it (transport, lunch). */
@Entity
@Table(name = "fee_lines", schema = "edu")
public class FeeLine {

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "structure_id", nullable = false)
    private FeeStructure parent;

    @Column(name = "description", nullable = false, length = 200)
    private String description;

    @Column(name = "income_account_code", nullable = false, length = 20)
    private String incomeAccountCode;

    @Column(name = "amount", nullable = false, precision = 19, scale = 2)
    private BigDecimal amount = BigDecimal.ZERO;

    /** Charged only to students with a boarding allocation in the term (boarding fee, meals for boarders). */
    @Column(name = "boarders_only", nullable = false)
    private boolean boardersOnly;

    /** Charged only to students opted in for the term (transport, lunch, trips): see FeeOptIn. */
    @Column(name = "optional", nullable = false)
    private boolean optional;

    protected FeeLine() { }

    FeeLine(FeeStructure parent, FeeStructure.NewLine line) {
        this.parent = parent;
        this.description = line.description().strip();
        this.incomeAccountCode = line.incomeAccountCode().strip();
        this.amount = line.amount();
        this.boardersOnly = line.boardersOnly();
        this.optional = line.optional();
    }

    /** What a student takes it by, and by which it is known as charged. */
    public String key() { return code(description); }

    public UUID getId() { return id; }

    public String getDescription() { return description; }

    public String getIncomeAccountCode() { return incomeAccountCode; }

    public BigDecimal getAmount() { return amount; }

    public boolean isBoardersOnly() { return boardersOnly; }

    public boolean isOptional() { return optional; }
}
