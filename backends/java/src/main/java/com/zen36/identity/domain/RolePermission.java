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

@Entity
@Table(name = "role_permissions", schema = "iam")
public class RolePermission {

    @Id
    @Column(name = "id")
    private UUID id = Ids.newId();

    @ManyToOne(optional = false, fetch = FetchType.LAZY)
    @JoinColumn(name = "role_id", nullable = false)
    private Role role;

    @Column(name = "permission", nullable = false, length = 100)
    private String permission;

    @Column(name = "is_proposed", nullable = false)
    private boolean proposed;

    protected RolePermission() { }

    RolePermission(Role role, String permission) {
        this.role = role;
        this.permission = permission;
        this.proposed = true;
    }

    void accept() { proposed = false; }

    public String getPermission() { return permission; }
    public boolean isProposed() { return proposed; }
}
