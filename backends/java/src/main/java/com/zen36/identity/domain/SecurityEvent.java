package com.zen36.identity.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.util.UUID;

/** iam.security_events: write-once trail of sign-ins, failures, lockouts and session ends (kinds as in .NET). */
@Entity
@Table(name = "security_events", schema = "iam")
public class SecurityEvent {

    public enum Kind {
        LoginSucceeded, LoginFailed, LockedOut, Locked, Unlocked, PasswordChanged, PasswordReset, LoggedOut, SessionsRevoked, RefreshReuseDetected,
        Bootstrap, PasswordExpiryChanged, SessionExpired, ScopeChanged, Enabled, AppKeyCreated, AppKeyRevoked, AppRefused
    }

    @Id
    @Column(name = "id")
    private UUID id = Ids.newId();

    @Column(name = "kind", nullable = false, length = 30)
    private String kind;

    @Column(name = "user_id")
    private UUID userId;

    @Column(name = "user_name", nullable = false, length = 100)
    private String userName;

    @Column(name = "actor", length = 100)
    private String actor;

    @Column(name = "ip", length = 45)
    private String ip;

    @Column(name = "detail", length = 500)
    private String detail;

    @Column(name = "at", nullable = false)
    private OffsetDateTime at;

    protected SecurityEvent() { }

    public SecurityEvent(Kind kind, UUID userId, String userName, String actor, String ip, String detail, OffsetDateTime at) {
        this.kind = kind.name();
        this.userId = userId;
        this.userName = userName.length() > 100 ? userName.substring(0, 100) : userName;
        this.actor = actor;
        this.ip = ip == null || ip.length() <= 45 ? ip : ip.substring(0, 45);
        this.detail = detail == null || detail.length() <= 500 ? detail : detail.substring(0, 500);
        this.at = at;
    }

    public String getKind() { return kind; }
    public UUID getUserId() { return userId; }
    public String getUserName() { return userName; }
    public String getActor() { return actor; }
    public String getIp() { return ip; }
    public String getDetail() { return detail; }
    public OffsetDateTime getAt() { return at; }
}
