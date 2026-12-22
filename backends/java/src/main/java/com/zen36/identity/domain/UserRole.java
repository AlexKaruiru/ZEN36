package com.zen36.identity.domain;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.util.UUID;
import org.hibernate.annotations.Immutable;

@Entity
@Immutable
@Table(name = "user_roles", schema = "iam")
public class UserRole {

    @Id
    @Column(name = "id")
    private UUID id;

    @Column(name = "role_id", nullable = false)
    private UUID roleId;

    @Column(name = "is_proposed", nullable = false)
    private boolean proposed;

    protected UserRole() { }

    public UUID getRoleId() { return roleId; }

    public boolean isProposed() { return proposed; }
}
