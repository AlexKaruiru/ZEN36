package com.zen36.crm.domain;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

/** A deal we may win, with its way through the stages. */
@Entity
@Table(name = "opportunities", schema = "crm")
public class Opportunity extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "account_id", nullable = false)
    private UUID accountId;

    @Column(name = "title", nullable = false, length = 200)
    private String title;

    @Column(name = "amount", nullable = false, precision = 19, scale = 4)
    private BigDecimal amount = BigDecimal.ZERO;

    @Column(name = "currency_code", nullable = false, length = 3)
    private String currencyCode;

    @Enumerated(EnumType.STRING)
    @Column(name = "stage", nullable = false, length = 20)
    private OpportunityStage stage;

    /** Win chance 0..100; defaults per stage, can be overridden. */
    @Column(name = "probability", nullable = false)
    private int probability;

    @Column(name = "expected_close")
    private LocalDate expectedClose;

    @Column(name = "owner", length = 100)
    private String owner;

    @Column(name = "closed_on")
    private LocalDate closedOn;

    @Column(name = "lost_reason", length = 500)
    private String lostReason;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("createdAt")
    private List<OpportunityStageChange> history = new ArrayList<>();

    protected Opportunity() { }

    /** What a user enters. No probability: the usual one of the stage. */
    public record Details(String title, BigDecimal amount, String currencyCode, Integer probability, LocalDate expectedClose, String owner) { }

    public static Opportunity create(String number, UUID accountId, OpportunityStage stage, Details details) {
        if (stage.isClosed()) {
            throw CrmErrors.stageInvalid(number).toException();
        }
        var opportunity = new Opportunity();
        opportunity.number = number;
        opportunity.accountId = accountId;
        opportunity.stage = stage;
        opportunity.change(details);
        return opportunity;
    }

    /** Everything but the account and the stage. */
    public void change(Details d) {
        checkOpen();
        title = CrmErrors.text(d.title(), 200);
        owner = CrmErrors.optional(d.owner(), 100);
        if (code(d.currencyCode()).length() != 3) {
            throw CrmErrors.AMOUNT_INVALID.toException();
        }
        amount = CrmErrors.amount(d.amount());
        currencyCode = code(d.currencyCode());
        probability = probabilityOf(stage, d.probability());
        expectedClose = d.expectedClose();
    }

    private static int probabilityOf(OpportunityStage stage, Integer given) {
        if (given != null && (given < 0 || given > 100)) {
            throw CrmErrors.PROBABILITY_INVALID.toException();
        }
        return given == null ? stage.usualProbability() : given;
    }

    public void moveTo(OpportunityStage to, Integer probability, LocalDate today, String note) {
        checkOpen();
        if (to.isClosed() || to == stage) {
            throw CrmErrors.stageInvalid(number).toException();
        }
        move(to, probabilityOf(to, probability), today, note);
    }

    public void win(LocalDate today, String note) {
        checkOpen();
        move(OpportunityStage.Won, OpportunityStage.Won.usualProbability(), today, note);
    }

    public void lose(LocalDate today, String reason) {
        checkOpen();
        lostReason = CrmErrors.text(reason, 500);
        move(OpportunityStage.Lost, OpportunityStage.Lost.usualProbability(), today, reason);
    }

    private void move(OpportunityStage to, int probability, LocalDate today, String note) {
        history.add(new OpportunityStageChange(this, stage, to, today, CrmErrors.optional(note, 500)));
        stage = to;
        this.probability = probability;
        closedOn = to.isClosed() ? today : null;
    }

    private void checkOpen() {
        if (stage.isClosed()) {
            throw CrmErrors.opportunityClosed(number).toException();
        }
    }

    public BigDecimal weightedAmount() { return amount.multiply(BigDecimal.valueOf(probability)).divide(BigDecimal.valueOf(100), 2, RoundingMode.HALF_EVEN); }

    public List<OpportunityStageChange> getHistory() { return history; }

    public String getNumber() { return number; }

    public UUID getAccountId() { return accountId; }

    public String getTitle() { return title; }

    public BigDecimal getAmount() { return amount; }

    public String getCurrencyCode() { return currencyCode; }

    public OpportunityStage getStage() { return stage; }

    public int getProbability() { return probability; }

    public LocalDate getExpectedClose() { return expectedClose; }

    public String getOwner() { return owner; }

    public LocalDate getClosedOn() { return closedOn; }

    public String getLostReason() { return lostReason; }
}
