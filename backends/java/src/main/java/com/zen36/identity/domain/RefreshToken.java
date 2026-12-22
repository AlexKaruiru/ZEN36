package com.zen36.identity.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.util.UUID;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;

/** iam.refresh_tokens: only the SHA-256 of the token is kept; one family per sign-in, rotated on every refresh. */
@Entity
@Table(name = "refresh_tokens", schema = "iam")
public class RefreshToken {

    @Id
    @Column(name = "id")
    private UUID id = Ids.newId();

    @Column(name = "user_id", nullable = false)
    private UUID userId;

    @Column(name = "family_id", nullable = false)
    private UUID familyId;

    @JdbcTypeCode(SqlTypes.CHAR)
    @Column(name = "token_hash", nullable = false, length = 64)
    private String tokenHash;

    @Column(name = "created_at", nullable = false)
    private OffsetDateTime createdAt;

    @Column(name = "expires_at", nullable = false)
    private OffsetDateTime expiresAt;

    @Column(name = "revoked_at")
    private OffsetDateTime revokedAt;

    @Column(name = "revoke_reason", length = 50)
    private String revokeReason;

    @Column(name = "created_by_ip", length = 45)
    private String createdByIp;

    protected RefreshToken() { }

    public RefreshToken(UUID userId, UUID familyId, String tokenHash, OffsetDateTime createdAt, OffsetDateTime expiresAt, String ip) {
        this.userId = userId;
        this.familyId = familyId;
        this.tokenHash = tokenHash;
        this.createdAt = createdAt;
        this.expiresAt = expiresAt;
        this.createdByIp = ip == null || ip.length() <= 45 ? ip : ip.substring(0, 45);
    }

    public UUID getUserId() { return userId; }

    public UUID getFamilyId() { return familyId; }

    public OffsetDateTime getCreatedAt() { return createdAt; }

    public String getRevokeReason() { return revokeReason; }

    public boolean isRevoked() { return revokedAt != null; }

    public boolean isActive(OffsetDateTime now) { return revokedAt == null && expiresAt.isAfter(now); }

    public void revoke(String reason, OffsetDateTime now) {
        if (revokedAt == null) {
            revokedAt = now;
            revokeReason = reason;
        }
    }
}
