package com.zen36.identity.domain;

import com.zen36.infrastructure.auditing.ApprovableEntity;
import jakarta.persistence.CascadeType;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.OneToMany;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.ArrayList;
import java.util.Collection;
import java.util.List;
import org.hibernate.annotations.SQLRestriction;

/**
 * A named set of permissions ("core.role", maker-checker). "*" grants every permission of the switched-on modules. A change
 * waits for approval; the approved set stays in force meanwhile. Same rules as Role in .NET.
 */
@Entity
@Table(name = "roles", schema = "iam")
@SQLRestriction("is_deleted = false")
public class Role extends ApprovableEntity {

    public static final String RECORD_TYPE = "core.role";
    public static final String ALL_PERMISSIONS = "*";

    @Column(name = "code", nullable = false, length = 30)
    private String code;

    @Column(name = "name", nullable = false, length = 100)
    private String name;

    @Column(name = "activated_at")
    private OffsetDateTime activatedAt;

    @OneToMany(mappedBy = "role", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private List<RolePermission> permissions = new ArrayList<>();

    protected Role() { }

    public static Role create(String code, String name, Collection<String> permissions) {
        if (!Texts.code(code, 2, 30, "_-") || !Texts.required(name, 100)) {
            throw IdentityErrors.TEXT_INVALID.toException();
        }
        var role = new Role();
        role.code = code.trim().toUpperCase();
        role.name = name.trim();
        role.addProposed(permissions);
        return role;
    }

    /** flush: old rows must go before equal new ones. */
    public void proposePermissions(Collection<String> wanted, Runnable flush) {
        markEdited();
        if (permissions.removeIf(RolePermission::isProposed)) {
            flush.run();
        }
        addProposed(wanted);
    }

    public void applyIfApproved(Runnable flush) {
        if (!isApproved()) {
            return;
        }
        var first = activatedAt == null;
        if (first) {
            activatedAt = OffsetDateTime.now(ZoneOffset.UTC);
        }
        if (first || permissions.stream().anyMatch(RolePermission::isProposed)) {
            if (permissions.removeIf(p -> !p.isProposed())) {
                flush.run();
            }
            permissions.forEach(RolePermission::accept);
        }
    }

    public void dropProposal() { permissions.removeIf(RolePermission::isProposed); }

    private void addProposed(Collection<String> wanted) {
        wanted.stream().map(String::trim).filter(p -> !p.isEmpty()).distinct().forEach(p -> permissions.add(new RolePermission(this, p)));
    }

    public String getCode() { return code; }
    public String getName() { return name; }
    public OffsetDateTime getActivatedAt() { return activatedAt; }

    public boolean isLive() { return activatedAt != null && !isDeleted(); }

    public List<String> activePermissions() { return permissions.stream().filter(p -> !p.isProposed()).map(RolePermission::getPermission).toList(); }

    public List<String> proposedPermissions() { return permissions.stream().filter(RolePermission::isProposed).map(RolePermission::getPermission).toList(); }
}
