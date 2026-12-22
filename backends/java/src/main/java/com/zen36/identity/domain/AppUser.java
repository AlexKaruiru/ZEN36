package com.zen36.identity.domain;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.FetchType;
import jakarta.persistence.Id;
import jakarta.persistence.OneToMany;
import jakarta.persistence.JoinColumn;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.Immutable;

/** iam.users, read only here (administration stays in .NET for now). */
@Entity
@Immutable
@Table(name = "users", schema = "iam")
public class AppUser {

    @Id
    @Column(name = "id")
    private UUID id;

    @Column(name = "user_name", nullable = false, length = 50)
    private String userName;

    @Column(name = "email", nullable = false, length = 254)
    private String email;

    @Column(name = "display_name", nullable = false, length = 100)
    private String displayName;

    @Column(name = "is_disabled", nullable = false)
    private boolean disabled;

    @Column(name = "is_deleted", nullable = false)
    private boolean deleted;

    @Column(name = "activated_at")
    private OffsetDateTime activatedAt;

    @OneToMany(fetch = FetchType.EAGER)
    @JoinColumn(name = "user_id")
    private List<UserRole> roles = new ArrayList<>();

    protected AppUser() { }

    public UUID getId() { return id; }

    public String getUserName() { return userName; }

    public String getEmail() { return email; }

    public String getDisplayName() { return displayName; }

    /** Same as CanSignIn in .NET: approved (activated), not disabled, not deleted. */
    public boolean canSignIn() { return activatedAt != null && !disabled && !deleted; }

    public List<UUID> activeRoleIds() { return roles.stream().filter(r -> !r.isProposed()).map(UserRole::getRoleId).toList(); }
}
