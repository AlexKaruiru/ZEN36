package com.zen36.identity.domain;

import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.time.LocalDate;
import java.time.OffsetDateTime;
import java.util.UUID;

/** One thing told to one person. The words are the frontend's; here is what they are about. */
@Entity
@Table(name = "notifications", schema = "iam")
public class Notification {

    /** What a person can choose for: each on its own. */
    public enum Category { Approvals, Decisions, Reminders, Tickets }

    public enum Delivery { Off, App, AppAndMail }

    public static final String WAITING = "waiting";

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "user_name", nullable = false, length = 100)
    private String userName;

    /** Told once per person: the same key again is the same news. */
    @Column(name = "key", nullable = false, length = 200)
    private String key;

    /** The record it is about, to take it off the lists of the other checkers once one of them decided. */
    @Column(name = "record_key", length = 100)
    private String recordKey;

    @Enumerated(EnumType.STRING)
    @Column(name = "category", nullable = false, length = 20)
    private Category category;

    /** "waiting", "approved", ..., or the kind of a reminder ("tax.return"). */
    @Column(name = "kind", nullable = false, length = 40)
    private String kind;

    @Column(name = "record_type", length = 50)
    private String recordType;

    @Column(name = "number", nullable = false, length = 300)
    private String number;

    @Column(name = "name", length = 300)
    private String name;

    @Column(name = "actor", length = 100)
    private String actor;

    @Column(name = "remarks", length = 500)
    private String remarks;

    @Column(name = "due")
    private LocalDate due;

    @Column(name = "path", nullable = false, length = 500)
    private String path;

    @Column(name = "created_at", nullable = false)
    private OffsetDateTime createdAt;

    @Column(name = "read_at")
    private OffsetDateTime readAt;

    /** There is nothing left to do: decided by someone else, corrected since, or deleted. */
    @Column(name = "closed_at")
    private OffsetDateTime closedAt;

    @Column(name = "by_mail", nullable = false)
    private boolean byMail;

    @Column(name = "mailed_at")
    private OffsetDateTime mailedAt;

    protected Notification() { }

    public Notification(String userName, String key, Category category, String kind, String recordType, String number, String path, boolean byMail, OffsetDateTime now) {
        this.userName = userName;
        this.key = key;
        this.category = category;
        this.kind = kind;
        this.recordType = recordType;
        this.number = cap(number, 300);
        this.path = path;
        this.byMail = byMail;
        this.createdAt = now;
    }

    public Notification from(String aboutRecord, String who, String why) {
        recordKey = aboutRecord;
        actor = who;
        remarks = cap(why, 500);
        return this;
    }

    public Notification about(String what) {
        name = cap(what, 300);
        return this;
    }

    public Notification due(String what, LocalDate on) {
        name = cap(what, 300);
        due = on;
        return this;
    }

    public void close(OffsetDateTime now) { closedAt = closedAt == null ? now : closedAt; }

    public void mailed(OffsetDateTime now) { mailedAt = now; }

    private static String cap(String text, int max) { return text != null && text.length() > max ? text.substring(0, max) : text; }

    public UUID getId() { return id; }
    public String getUserName() { return userName; }
    public String getKey() { return key; }
    public String getRecordKey() { return recordKey; }
    public Category getCategory() { return category; }
    public String getKind() { return kind; }
    public String getRecordType() { return recordType; }
    public String getNumber() { return number; }
    public String getName() { return name; }
    public String getActor() { return actor; }
    public String getRemarks() { return remarks; }
    public LocalDate getDue() { return due; }
    public String getPath() { return path; }
    public OffsetDateTime getCreatedAt() { return createdAt; }
    public OffsetDateTime getReadAt() { return readAt; }
    public OffsetDateTime getClosedAt() { return closedAt; }
}
