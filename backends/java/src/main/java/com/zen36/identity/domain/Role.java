package com.zen36.identity.domain;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.FetchType;
import jakarta.persistence.Id;
import jakarta.persistence.JoinColumn;
import jakarta.persistence.OneToMany;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.Immutable;

/** iam.roles with their permissions, read only here. "*" = every permission. */
@Entity
@Immutable
@Table(name = "roles", schema = "iam")
public class Role {

    public static final String ALL_PERMISSIONS = "*";

    @Id
    @Column(name = "id")
    private UUID id;

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "activated_at")
    private OffsetDateTime activatedAt;

    @Column(name = "is_deleted", nullable = false)
    private boolean deleted;

    @OneToMany(fetch = FetchType.EAGER)
    @JoinColumn(name = "role_id")
    private List<RolePermission> permissions = new ArrayList<>();

    protected Role() { }

    public boolean isLive() { return activatedAt != null && !deleted; }

    public List<String> activePermissions() { return permissions.stream().filter(p -> !p.isProposed()).map(RolePermission::getPermission).toList(); }
}
