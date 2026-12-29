package com.zen36.legal.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.code;
import static com.zen36.sharedkernel.Checks.fits;
import static com.zen36.sharedkernel.Checks.longer;
import static com.zen36.sharedkernel.Checks.unfit;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import com.zen36.infrastructure.auditing.ApprovalStatus;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import org.hibernate.annotations.SQLRestriction;

/** A contract in the register (approval per policy "legal.contract"). Renewals extend the end date and are kept as history. Reminders flag it when the notice date
 * (end date less notice days) is near. */
@Entity
@Table(name = "contracts", schema = "legal")
@SQLRestriction("is_deleted = false")
public class LegalContract extends ApprovableEntity {

    public static final String RECORD_TYPE = "legal.contract";
    private static final int MOST_NOTICE_DAYS = 3650;
    private static final int MOST_TERM_MONTHS = 120;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "title", nullable = false, length = 200)
    private String title;

    @Column(name = "counterparty", nullable = false, length = 200)
    private String counterparty;

    @Column(name = "contract_type", length = 50)
    private String contractType;

    @Column(name = "owner", length = 100)
    private String owner;

    @Column(name = "value", precision = 19, scale = 4)
    private BigDecimal value;

    @Column(name = "currency_code", length = 3)
    private String currencyCode;

    @Column(name = "start_date", nullable = false)
    private LocalDate startDate;

    @Column(name = "end_date")
    private LocalDate endDate;

    @Column(name = "notice_days", nullable = false)
    private int noticeDays;

    @Column(name = "auto_renew", nullable = false)
    private boolean autoRenew;

    @Column(name = "renewal_term_months")
    private Integer renewalTermMonths;

    @Column(name = "terminated_on")
    private LocalDate terminatedOn;

    @Column(name = "termination_reason", length = 1000)
    private String terminationReason;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    @OrderBy("newEndDate")
    private List<ContractRenewal> renewals = new ArrayList<>();

    protected LegalContract() { }

    public LegalContract(String number, Terms terms) {
        this.number = number;
        setTerms(terms);
    }

    /** What was agreed. value null: none was; renewalTermMonths only with autoRenew. */
    public record Terms(String title, String counterparty, String contractType, String owner, BigDecimal value, String currency, LocalDate start, LocalDate end, int noticeDays, boolean autoRenew,
                        Integer renewalTermMonths) { }

    /** Last day notice can be given; null with no end date. */
    public LocalDate noticeDate() { return endDate == null ? null : endDate.minusDays(noticeDays); }

    /** Still to be decided on: one that renews by itself stays until the renewal is recorded. */
    public boolean needsNotice(LocalDate today) {
        var state = stateOn(today);
        return endDate != null && (state == ContractState.Active || state == ContractState.Expired && autoRenew);
    }

    public ContractState stateOn(LocalDate today) {
        if (getStatus() == ApprovalStatus.Pending) {
            return ContractState.PendingApproval;
        }
        if (getStatus() == ApprovalStatus.Rejected) {
            return ContractState.Rejected;
        }
        if (terminatedOn != null) {
            return ContractState.Terminated;
        }
        return endDate != null && endDate.isBefore(today) ? ContractState.Expired : ContractState.Active;
    }

    /** Corrects a contract that still waits for approval; whoever does may then not approve it. */
    public void correct(Terms terms) {
        if (getStatus() != ApprovalStatus.Pending) {
            throw LegalErrors.contractDecided(number).toException();
        }
        setTerms(terms);
        markEdited();
    }

    private void setTerms(Terms t) {
        if (unfit(t.title(), 200) || unfit(t.counterparty(), 200) || longer(clean(t.contractType()), 50) || longer(clean(t.owner()), 100)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        if (t.end() != null && t.end().isBefore(t.start())) {
            throw LegalErrors.DATES_INVALID.toException();
        }
        var currency = t.currency() == null ? null : code(t.currency());
        if (!worth(t.value(), currency) || t.noticeDays() < 0 || t.noticeDays() > MOST_NOTICE_DAYS || !renewal(t)) {
            throw LegalErrors.CONTRACT_TERMS_INVALID.toException();
        }
        title = t.title().trim();
        counterparty = t.counterparty().trim();
        contractType = clean(t.contractType());
        owner = clean(t.owner());
        value = t.value();
        currencyCode = currency;
        startDate = t.start();
        endDate = t.end();
        noticeDays = t.noticeDays();
        autoRenew = t.autoRenew();
        renewalTermMonths = t.renewalTermMonths();
    }

    private static boolean worth(BigDecimal value, String currency) {
        return value == null ? currency == null : value.signum() >= 0 && fits(value, 2) && currency != null && currency.length() == 3;
    }

    private static boolean renewal(Terms t) {
        var months = t.renewalTermMonths();
        return t.autoRenew() ? t.end() != null && months != null && months >= 1 && months <= MOST_TERM_MONTHS : months == null;
    }

    /** Extends the end date (to newEnd, or by the renewal term when not given). */
    public void renew(LocalDate today, LocalDate newEnd, String note) {
        var state = stateOn(today);
        if (state != ContractState.Active && state != ContractState.Expired || endDate == null) {
            throw LegalErrors.contractNotActive(number).toException();
        }
        var target = newEnd == null && renewalTermMonths != null ? endDate.plusMonths(renewalTermMonths) : newEnd;
        if (target == null || !target.isAfter(endDate) || longer(clean(note), 1000)) {
            throw LegalErrors.renewalInvalid(number).toException();
        }
        renewals.add(new ContractRenewal(this, endDate, target, clean(note)));
        endDate = target;
    }

    public void terminate(LocalDate today, LocalDate on, String reason) {
        if (stateOn(today) != ContractState.Active) {
            throw LegalErrors.contractNotActive(number).toException();
        }
        if (unfit(reason, 1000)) {
            throw LegalErrors.TEXT_INVALID.toException();
        }
        if (on.isBefore(startDate)) {
            throw LegalErrors.DATES_INVALID.toException();
        }
        terminatedOn = on;
        terminationReason = reason.trim();
    }

    public List<ContractRenewal> getRenewals() { return renewals; }

    public String getNumber() { return number; }

    public String getTitle() { return title; }

    public String getCounterparty() { return counterparty; }

    public String getContractType() { return contractType; }

    public String getOwner() { return owner; }

    public BigDecimal getValue() { return value; }

    public String getCurrencyCode() { return currencyCode; }

    public LocalDate getStartDate() { return startDate; }

    public LocalDate getEndDate() { return endDate; }

    public int getNoticeDays() { return noticeDays; }

    public boolean isAutoRenew() { return autoRenew; }

    public Integer getRenewalTermMonths() { return renewalTermMonths; }

    public LocalDate getTerminatedOn() { return terminatedOn; }

    public String getTerminationReason() { return terminationReason; }
}
