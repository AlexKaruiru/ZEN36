package com.zen36.identity.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.time.OffsetDateTime;
import java.util.HexFormat;
import java.util.UUID;

/** A key of an app: only its hash is kept. It is withdrawn, never deleted. Same form of key as in .NET. */
@Entity
@Table(name = "app_keys", schema = "iam")
public class AppKey {

    private static final String MARK = "zen36_";
    private static final int SHOWN = MARK.length() + 12;
    private static final SecureRandom RANDOM = new SecureRandom();

    /** The whole key, once. */
    public record Made(AppKey row, String key) { }

    @Id
    @Column(name = "id")
    private UUID id = Ids.newId();

    @Column(name = "app_id", nullable = false)
    private UUID appId;

    @Column(name = "prefix", nullable = false, length = 20)
    private String prefix;

    @Column(name = "key_hash", nullable = false, length = 64)
    private String keyHash;

    @Column(name = "created_by", nullable = false, length = 100)
    private String createdBy;

    @Column(name = "created_at", nullable = false)
    private OffsetDateTime createdAt;

    @Column(name = "expires_at", nullable = false)
    private OffsetDateTime expiresAt;

    @Column(name = "revoked_by", length = 100)
    private String revokedBy;

    @Column(name = "revoked_at")
    private OffsetDateTime revokedAt;

    @Column(name = "last_used_at")
    private OffsetDateTime lastUsedAt;

    @Column(name = "last_address", length = 45)
    private String lastAddress;

    protected AppKey() { }

    /** "zen36_" + 12 characters that may be shown + "_" + 256 random bits. */
    public static Made create(UUID appId, String createdBy, int validDays, OffsetDateTime now) {
        var row = new AppKey();
        row.appId = appId;
        row.prefix = MARK + random(6);
        var key = row.prefix + "_" + random(32);
        row.keyHash = hash(key);
        row.createdBy = createdBy;
        row.createdAt = now;
        row.expiresAt = now.plusDays(validDays);
        return new Made(row, key);
    }

    /** The key is random and long, so a plain hash is enough (unlike a password). */
    private static String hash(String key) {
        try {
            return HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(key.getBytes(StandardCharsets.UTF_8)));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    private static String random(int bytes) {
        var b = new byte[bytes];
        RANDOM.nextBytes(b);
        return HexFormat.of().formatHex(b);
    }

    /** Null: not a key of ours. */
    public static String prefixOf(String key) { return key.startsWith(MARK) && key.length() == SHOWN + 1 + 64 ? key.substring(0, SHOWN) : null; }

    public boolean matches(String key) { return MessageDigest.isEqual(keyHash.getBytes(StandardCharsets.US_ASCII), hash(key).getBytes(StandardCharsets.US_ASCII)); }

    public boolean works(OffsetDateTime now) { return revokedAt == null && now.isBefore(expiresAt); }

    public void revoke(String by, OffsetDateTime now) {
        revokedBy = by;
        revokedAt = now;
    }

    /** Written at most once a minute. */
    public void used(String address, OffsetDateTime now) {
        if (lastUsedAt == null || !now.isBefore(lastUsedAt.plusMinutes(1)) || !java.util.Objects.equals(lastAddress, address)) {
            lastUsedAt = now;
            lastAddress = address;
        }
    }

    public UUID getId() { return id; }
    public UUID getAppId() { return appId; }
    public String getPrefix() { return prefix; }
    public String getCreatedBy() { return createdBy; }
    public OffsetDateTime getCreatedAt() { return createdAt; }
    public OffsetDateTime getExpiresAt() { return expiresAt; }
    public String getRevokedBy() { return revokedBy; }
    public OffsetDateTime getRevokedAt() { return revokedAt; }
    public OffsetDateTime getLastUsedAt() { return lastUsedAt; }
    public String getLastAddress() { return lastAddress; }
}
