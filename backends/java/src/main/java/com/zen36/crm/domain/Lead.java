package com.zen36.crm.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.math.BigDecimal;
import java.util.UUID;

/** Somebody who may become a customer. Converted, it points at the account, contact and opportunity made of it. */
@Entity
@Table(name = "leads", schema = "crm")
public class Lead extends AuditableEntity {

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "full_name", nullable = false, length = 200)
    private String fullName;

    @Column(name = "company", length = 200)
    private String company;

    @Column(name = "email", length = 254)
    private String email;

    @Column(name = "phone", length = 30)
    private String phone;

    @Column(name = "source", length = 50)
    private String source;

    @Column(name = "owner", length = 100)
    private String owner;

    @Column(name = "estimated_value", precision = 19, scale = 4)
    private BigDecimal estimatedValue;

    @Column(name = "disqualify_reason", length = 500)
    private String disqualifyReason;

    @Column(name = "account_id")
    private UUID accountId;

    @Column(name = "contact_id")
    private UUID contactId;

    @Column(name = "opportunity_id")
    private UUID opportunityId;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private LeadStatus status = LeadStatus.New;

    protected Lead() { }

    /** What a user enters. */
    public record Details(String fullName, String company, String email, String phone, String source, String owner, BigDecimal estimatedValue) { }

    public static Lead create(String number, Details details) {
        var lead = new Lead();
        lead.number = number;
        lead.change(details);
        return lead;
    }

    public void change(Details d) {
        checkOpen();
        fullName = CrmErrors.text(d.fullName(), 200);
        company = CrmErrors.optional(d.company(), 200);
        phone = CrmErrors.optional(d.phone(), 30);
        source = CrmErrors.optional(d.source(), 50);
        owner = CrmErrors.optional(d.owner(), 100);
        email = CrmErrors.email(CrmErrors.optional(d.email(), 254));
        estimatedValue = CrmErrors.amount(d.estimatedValue());
    }

    public void qualify() {
        checkOpen();
        status = LeadStatus.Qualified;
    }

    public void disqualify(String reason) {
        checkOpen();
        disqualifyReason = CrmErrors.text(reason, 500);
        status = LeadStatus.Disqualified;
    }

    public void markConverted(UUID accountId, UUID contactId, UUID opportunityId) {
        checkOpen();
        status = LeadStatus.Converted;
        this.accountId = accountId;
        this.contactId = contactId;
        this.opportunityId = opportunityId;
    }

    public void checkOpen() {
        if (status == LeadStatus.Converted || status == LeadStatus.Disqualified) {
            throw CrmErrors.leadClosed(number).toException();
        }
    }

    /** The company, or the person where there is none. */
    public String accountName() { return company == null ? fullName : company; }

    public String getNumber() { return number; }

    public String getFullName() { return fullName; }

    public String getCompany() { return company; }

    public String getEmail() { return email; }

    public String getPhone() { return phone; }

    public String getSource() { return source; }

    public String getOwner() { return owner; }

    public BigDecimal getEstimatedValue() { return estimatedValue; }

    public String getDisqualifyReason() { return disqualifyReason; }

    public UUID getAccountId() { return accountId; }

    public UUID getContactId() { return contactId; }

    public UUID getOpportunityId() { return opportunityId; }

    public LeadStatus getStatus() { return status; }
}
