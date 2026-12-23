package com.zen36.identity.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.FetchType;
import jakarta.persistence.Id;
import jakarta.persistence.JoinColumn;
import jakarta.persistence.ManyToOne;
import jakarta.persistence.Table;
import java.util.UUID;

/** A role of a user; proposed rows wait for approval, the others are in force. */
@Entity
@Table(name = "user_roles", schema = "iam")
public class UserRole {

    @Id
    @Column(name = "id")
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "user_id", nullable = false)
    private AppUser user;

    @Column(name = "role_id", nullable = false)
    private UUID roleId;

    @Column(name = "is_proposed", nullable = false)
    private boolean proposed;

    protected UserRole() { }

    UserRole(AppUser user, UUID roleId) {
        this.user = user;
        this.roleId = roleId;
        this.proposed = true;
    }

    void accept() { proposed = false; }

    public UUID getRoleId() { return roleId; }
    public boolean isProposed() { return proposed; }
}
