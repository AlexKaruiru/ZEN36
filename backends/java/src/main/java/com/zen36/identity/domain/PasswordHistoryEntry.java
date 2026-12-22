package com.zen36.identity.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.util.UUID;

@Entity
@Table(name = "password_history", schema = "iam")
public class PasswordHistoryEntry {

    @Id
    @Column(name = "id")
    private UUID id = Ids.newId();

    @Column(name = "user_id", nullable = false)
    private UUID userId;

    @Column(name = "password_hash", nullable = false, length = 200)
    private String passwordHash;

    @Column(name = "changed_at", nullable = false)
    private OffsetDateTime changedAt;

    protected PasswordHistoryEntry() { }

    public PasswordHistoryEntry(UUID userId, String passwordHash, OffsetDateTime changedAt) {
        this.userId = userId;
        this.passwordHash = passwordHash;
        this.changedAt = changedAt;
    }

    public String getPasswordHash() { return passwordHash; }
}
