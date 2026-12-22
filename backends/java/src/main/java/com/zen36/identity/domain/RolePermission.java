package com.zen36.identity.domain;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.util.UUID;
import org.hibernate.annotations.Immutable;

@Entity
@Immutable
@Table(name = "role_permissions", schema = "iam")
public class RolePermission {

    @Id
    @Column(name = "id")
    private UUID id;

    @Column(name = "permission", nullable = false, length = 100)
    private String permission;

    @Column(name = "is_proposed", nullable = false)
    private boolean proposed;

    protected RolePermission() { }

    public String getPermission() { return permission; }

    public boolean isProposed() { return proposed; }
}
