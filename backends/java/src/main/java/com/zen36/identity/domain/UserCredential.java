package com.zen36.identity.domain;

import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.util.UUID;

/** iam.user_credentials (id = the user's id). Same lockout, expiry and change rules as UserCredential in .NET. */
@Entity
@Table(name = "user_credentials", schema = "iam")
public class UserCredential {

    @Id
    @Column(name = "id")
    private UUID id;

    @Column(name = "password_hash", nullable = false, length = 200)
    private String passwordHash;

    @Column(name = "password_changed_at", nullable = false)
    private OffsetDateTime passwordChangedAt;

    @Column(name = "must_change_password", nullable = false)
    private boolean mustChangePassword;

    @Column(name = "failed_attempts", nullable = false)
    private int failedAttempts;

    @Column(name = "locked_at")
    private OffsetDateTime lockedAt;

    @Column(name = "lock_reason", length = 200)
    private String lockReason;

    @Column(name = "last_login_at")
    private OffsetDateTime lastLoginAt;

    @Column(name = "password_never_expires", nullable = false)
    private boolean passwordNeverExpires;

    protected UserCredential() { }

    public UserCredential(UUID userId, String passwordHash, boolean mustChange, OffsetDateTime now) {
        this.id = userId;
        this.passwordHash = passwordHash;
        this.mustChangePassword = mustChange;
        this.passwordChangedAt = now;
    }

    public String getPasswordHash() { return passwordHash; }

    public boolean mustChangePassword() { return mustChangePassword; }

    public int getFailedAttempts() { return failedAttempts; }

    public String getLockReason() { return lockReason; }

    public boolean isLocked() { return lockedAt != null; }

    /** True when this failure locked the account. */
    public boolean recordFailure(int maxAttempts, OffsetDateTime now) {
        if (isLocked()) {
            return false;
        }
        failedAttempts++;
        if (failedAttempts < maxAttempts) {
            return false;
        }
        lock(failedAttempts + " wrong passwords in a row", now);
        return true;
    }

    public void recordSuccess(OffsetDateTime now, int passwordExpiryDays) {
        failedAttempts = 0;
        lastLoginAt = now;
        if (!passwordNeverExpires && passwordExpiryDays > 0 && !passwordChangedAt.plusDays(passwordExpiryDays).isAfter(now)) {
            mustChangePassword = true;
        }
    }

    public void rehash(String hash) { passwordHash = hash; }

    public void setPassword(String hash, boolean mustChange, OffsetDateTime now) {
        passwordHash = hash;
        mustChangePassword = mustChange;
        passwordChangedAt = now;
        failedAttempts = 0;
    }

    public void lock(String reason, OffsetDateTime now) {
        lockedAt = now;
        lockReason = reason.length() > 200 ? reason.substring(0, 200) : reason;
    }

    public void unlock() {
        lockedAt = null;
        lockReason = null;
        failedAttempts = 0;
    }

    /** For super users and service accounts: password expiry does not apply. */
    public void setPasswordNeverExpires(boolean value) { passwordNeverExpires = value; }

    public UUID getId() { return id; }
    public boolean isPasswordNeverExpires() { return passwordNeverExpires; }
    public OffsetDateTime getLastLoginAt() { return lastLoginAt; }
}
