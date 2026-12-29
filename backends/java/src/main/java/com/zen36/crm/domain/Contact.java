package com.zen36.crm.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.util.UUID;

/** A person to talk to, of an account or alone. */
@Entity
@Table(name = "contacts", schema = "crm")
public class Contact extends AuditableEntity {

    @Column(name = "account_id")
    private UUID accountId;

    @Column(name = "full_name", nullable = false, length = 200)
    private String fullName;

    @Column(name = "job_title", length = 100)
    private String jobTitle;

    @Column(name = "email", length = 254)
    private String email;

    @Column(name = "phone", length = 30)
    private String phone;

    protected Contact() { }

    public static Contact create(UUID accountId, String fullName, String jobTitle, String email, String phone) {
        var contact = new Contact();
        contact.accountId = accountId;
        contact.change(fullName, jobTitle, email, phone);
        return contact;
    }

    public void change(String fullName, String jobTitle, String email, String phone) {
        this.fullName = CrmErrors.text(fullName, 200);
        this.jobTitle = CrmErrors.optional(jobTitle, 100);
        this.phone = CrmErrors.optional(phone, 30);
        this.email = CrmErrors.email(CrmErrors.optional(email, 254));
    }

    public UUID getAccountId() { return accountId; }

    public String getFullName() { return fullName; }

    public String getJobTitle() { return jobTitle; }

    public String getEmail() { return email; }

    public String getPhone() { return phone; }
}
