package com.zen36.crm.domain;

import static com.zen36.sharedkernel.Checks.code;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;

/** A company or person we sell to or serve. customerCode links to the AR customer once one exists. */
@Entity
@Table(name = "accounts", schema = "crm")
public class CrmAccount extends AuditableEntity {

    @Column(name = "name", nullable = false, length = 200)
    private String name;

    @Column(name = "industry", length = 50)
    private String industry;

    @Column(name = "email", length = 254)
    private String email;

    @Column(name = "phone", length = 30)
    private String phone;

    @Column(name = "website", length = 200)
    private String website;

    @Column(name = "owner", length = 100)
    private String owner;

    @Column(name = "customer_code", length = 50)
    private String customerCode;

    protected CrmAccount() { }

    /** What a user enters. */
    public record Details(String name, String industry, String email, String phone, String website, String owner, String customerCode) { }

    public static CrmAccount create(Details details) {
        var account = new CrmAccount();
        account.change(details);
        return account;
    }

    public void change(Details d) {
        name = CrmErrors.text(d.name(), 200);
        industry = CrmErrors.optional(d.industry(), 50);
        phone = CrmErrors.optional(d.phone(), 30);
        website = CrmErrors.optional(d.website(), 200);
        owner = CrmErrors.optional(d.owner(), 100);
        customerCode = CrmErrors.optional(d.customerCode() == null ? null : code(d.customerCode()), 50);
        email = CrmErrors.email(CrmErrors.optional(d.email(), 254));
    }

    public String getName() { return name; }

    public String getIndustry() { return industry; }

    public String getEmail() { return email; }

    public String getPhone() { return phone; }

    public String getWebsite() { return website; }

    public String getOwner() { return owner; }

    public String getCustomerCode() { return customerCode; }
}
