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
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/**
 * A person who signs in. New users and role changes are maker-checker ("core.user"): until approved, a new user cannot sign
 * in and an existing one keeps the roles approved before. Same rules as AppUser in .NET.
 */
@Entity
@Table(name = "users", schema = "iam")
@SQLRestriction("is_deleted = false")
public class AppUser extends ApprovableEntity {

    public static final String RECORD_TYPE = "core.user";

    @Column(name = "user_name", nullable = false, length = 50)
    private String userName;

    @Column(name = "email", nullable = false, length = 254)
    private String email;

    @Column(name = "display_name", nullable = false, length = 100)
    private String displayName;

    @Column(name = "is_disabled", nullable = false)
    private boolean isDisabled;

    /** Set when first approved; null means the user never could sign in. */
    @Column(name = "activated_at")
    private OffsetDateTime activatedAt;

    @OneToMany(mappedBy = "user", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private List<UserRole> roles = new ArrayList<>();

    protected AppUser() { }

    public static AppUser create(String userName, String email, String displayName, Collection<UUID> roleIds) {
        if (!Texts.code(userName, 3, 50, "._-") || !Texts.required(displayName, 100) || !Texts.email(email == null ? null : email.trim())) {
            throw IdentityErrors.TEXT_INVALID.toException();
        }
        if (roleIds.isEmpty()) {
            throw IdentityErrors.NO_ROLES.toException();
        }
        var user = new AppUser();
        user.userName = userName.trim().toLowerCase();
        user.email = email.trim().toLowerCase();
        user.displayName = displayName.trim();
        roleIds.stream().distinct().forEach(id -> user.roles.add(new UserRole(user, id)));
        return user;
    }

    /** The new role set waits for approval; the current one stays in force. flush: old rows must go before equal new ones. */
    public void proposeRoles(Collection<UUID> roleIds, Runnable flush) {
        if (roleIds.isEmpty()) {
            throw IdentityErrors.NO_ROLES.toException();
        }
        markEdited();
        if (roles.removeIf(UserRole::isProposed)) {
            flush.run();
        }
        roleIds.stream().distinct().forEach(id -> roles.add(new UserRole(this, id)));
    }

    /** Call after an approval: the proposed roles take over. */
    public void applyIfApproved(Runnable flush) {
        if (!isApproved() || roles.stream().noneMatch(UserRole::isProposed)) {
            return;
        }
        if (activatedAt == null) {
            activatedAt = OffsetDateTime.now(ZoneOffset.UTC);
        }
        if (roles.removeIf(r -> !r.isProposed())) {
            flush.run();
        }
        roles.forEach(UserRole::accept);
    }

    /** Call after a rejection: the proposal is dropped, the approved roles stay. */
    public void dropProposal() { roles.removeIf(UserRole::isProposed); }

    public void setDisabled(boolean disabled) { isDisabled = disabled; }

    public String getUserName() { return userName; }
    public String getEmail() { return email; }
    public String getDisplayName() { return displayName; }
    public boolean isDisabled() { return isDisabled; }
    public OffsetDateTime getActivatedAt() { return activatedAt; }

    /** Approved once (activated), not disabled, not deleted. */
    public boolean canSignIn() { return activatedAt != null && !isDisabled && !isDeleted(); }

    public List<UUID> activeRoleIds() { return roles.stream().filter(r -> !r.isProposed()).map(UserRole::getRoleId).toList(); }

    public List<UUID> proposedRoleIds() { return roles.stream().filter(UserRole::isProposed).map(UserRole::getRoleId).toList(); }
}
