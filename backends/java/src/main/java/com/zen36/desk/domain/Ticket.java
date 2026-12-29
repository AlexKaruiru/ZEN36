package com.zen36.desk.domain;

import static com.zen36.sharedkernel.Checks.clean;
import static com.zen36.sharedkernel.Checks.longer;

import com.zen36.infrastructure.auditing.AuditErrors;
import com.zen36.infrastructure.auditing.SoftDeletableEntity;
import jakarta.persistence.*;
import java.time.Duration;
import java.time.OffsetDateTime;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.SQLRestriction;

/** A task one member of staff gives to another. Every step leaves an event. Changed only with its row locked, so of two steps at the same moment the second one sees the first. */
@Entity(name = "StaffTicket")
@Table(name = "tickets", schema = "desk")
@SQLRestriction("is_deleted = false")
public class Ticket extends SoftDeletableEntity {

    public static final int MAX_TITLE = 200;
    static final int MAX_TEXT = 5000;

    @Column(name = "number", nullable = false, length = 20)
    private String number;

    @Column(name = "title", nullable = false, length = 200)
    private String title;

    @Column(name = "description", length = 5000)
    private String description;

    @Column(name = "category_id", nullable = false)
    private UUID categoryId;

    @Enumerated(EnumType.STRING)
    @Column(name = "severity", nullable = false, length = 20)
    private Severity severity;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private TicketStatus status = TicketStatus.Open;

    @Column(name = "stage_id", nullable = false)
    private UUID stageId;

    @Column(name = "stage_since", nullable = false)
    private OffsetDateTime stageSince;

    @Column(name = "assigned_to", length = 100)
    private String assignedTo;

    @Column(name = "opened_at", nullable = false)
    private OffsetDateTime openedAt;

    @Column(name = "answer_by", nullable = false)
    private OffsetDateTime answerBy;

    @Column(name = "due_at", nullable = false)
    private OffsetDateTime dueAt;

    @Column(name = "answered_at")
    private OffsetDateTime answeredAt;

    @Column(name = "answered_by", length = 100)
    private String answeredBy;

    /** Working minutes it took, counted then: later changes of the working hours do not change a past figure. */
    @Column(name = "answer_minutes")
    private Integer answerMinutes;

    /** When the late answer was noticed. */
    @Column(name = "answer_late_at")
    private OffsetDateTime answerLateAt;

    @Column(name = "escalated_at")
    private OffsetDateTime escalatedAt;

    @Column(name = "resolved_at")
    private OffsetDateTime resolvedAt;

    /** Who had it when it was solved: it counts for them. */
    @Column(name = "resolved_by", length = 100)
    private String resolvedBy;

    @Column(name = "resolution", length = 5000)
    private String resolution;

    @Column(name = "resolve_minutes")
    private Integer resolveMinutes;

    @Column(name = "reopen_count", nullable = false)
    private int reopenCount;

    /** Of two changes at the same moment one is refused. */
    @Column(name = "version", nullable = false)
    private int version;

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private final List<TicketEvent> events = new ArrayList<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST)
    private final List<TicketComment> comments = new ArrayList<>();

    @OneToMany(mappedBy = "parent", cascade = CascadeType.PERSIST, orphanRemoval = true)
    private final List<TicketFile> files = new ArrayList<>();

    protected Ticket() { }

    public Ticket(String number, String title, String description, UUID categoryId, SeverityLevel level, String assignedTo, String by, OffsetDateTime now, WorkingCalendar calendar, TicketStage stage) {
        this.number = number;
        this.categoryId = categoryId;
        this.assignedTo = DeskErrors.user(assignedTo);
        openedAt = now;
        setText(title, description);
        enter(stage, now);
        setDeadlines(level, calendar, now);
        log(TicketEventKind.Created, by, now, null, this.assignedTo, null);
    }

    public boolean isOpen() { return status == TicketStatus.Open || status == TicketStatus.InProgress; }

    public boolean isLate(OffsetDateTime now) { return (resolvedAt == null ? now : resolvedAt).isAfter(dueAt); }

    public void edit(String newTitle, String newDescription, UUID category, SeverityLevel level, String by, OffsetDateTime now, WorkingCalendar calendar) {
        checkOpen();
        var oldSeverity = severity;
        var before = Arrays.asList(title, description, categoryId);
        setText(newTitle, newDescription);
        categoryId = category;
        if (level.getSeverity() != oldSeverity) {
            setDeadlines(level, calendar, now);
            log(TicketEventKind.Edited, by, now, oldSeverity.name(), severity.name(), null);
        } else if (!before.equals(Arrays.asList(title, description, categoryId))) {
            log(TicketEventKind.Edited, by, now, null, null, null);
        }
    }

    /** stage: where it goes while it is not solved, as the next person has not started. In testing it stays, and the next person tests. */
    public void assign(String to, String note, String by, OffsetDateTime now, TicketStage stage) {
        if (!isOpen() && status != TicketStatus.Testing) {
            throw DeskErrors.status(number, status).toException();
        }
        var who = DeskErrors.user(to);
        if (who == null || who.length() > 100 || who.equals(assignedTo) || longer(note, TicketEvent.MAX_NOTE)) {
            throw DeskErrors.invalid("Choose someone else than who has it now; a note has up to 500 characters.").toException();
        }
        log(TicketEventKind.Assigned, by, now, assignedTo, who, clean(note));
        assignedTo = who;
        if (isOpen()) {
            enter(stage, now);
        }
    }

    /** Whether a ticket like this one can come to such a stage at all; who may do it is asked elsewhere. */
    public boolean canGoTo(StageKind kind) {
        if (status == TicketStatus.Closed) {
            return false;
        }
        if (!isOpen()) {
            return kind != StageKind.New && kind != StageKind.Assigned;
        }
        if (status == TicketStatus.Open && kind == StageKind.New) {
            return assignedTo == null;
        }
        if (status == TicketStatus.Open && (kind == StageKind.Assigned || kind == StageKind.InProgress)) {
            return assignedTo != null;
        }
        return kind == StageKind.InProgress || kind == StageKind.Solved || kind == StageKind.Testing;
    }

    /** To another stage. What that does follows from what the two stages mean. */
    public void move(TicketStage from, TicketStage to, String text, String by, OffsetDateTime now, WorkingCalendar calendar) {
        if (!to.isActive() || to.getId().equals(stageId) || !canGoTo(to.getKind())) {
            throw DeskErrors.status(number, status).toException();
        }
        var next = to.status();
        var kind = TicketEventKind.Moved;
        if (isOpen() && (next == TicketStatus.Resolved || next == TicketStatus.Testing)) {
            solve(text, by, now, calendar);
            kind = TicketEventKind.Resolved;
        } else if (longer(text, TicketEvent.MAX_NOTE)) {
            throw DeskErrors.invalid("A note has up to " + TicketEvent.MAX_NOTE + " characters.").toException();
        } else if (!isOpen() && next == TicketStatus.InProgress) {
            openAgain(text);
            kind = TicketEventKind.Reopened;
        } else if (status == TicketStatus.Open && next == TicketStatus.InProgress) {
            answer(by, now, calendar);
            kind = TicketEventKind.Started;
        } else if (next == TicketStatus.Closed) {
            kind = TicketEventKind.Closed;
        }
        enter(to, now);
        log(kind, by, now, from.getName(), to.getName(), clean(text) == null ? null : cut(clean(text)));
    }

    private void solve(String text, String by, OffsetDateTime now, WorkingCalendar calendar) {
        if (DeskErrors.unfitText(text, MAX_TEXT)) {
            throw DeskErrors.invalid("Say what was done, in up to " + MAX_TEXT + " characters.").toException();
        }
        assignedTo = assignedTo == null ? by : assignedTo;
        answer(assignedTo, now, calendar);
        resolution = text.strip();
        resolvedAt = now;
        resolvedBy = assignedTo;
        resolveMinutes = minutes(calendar, now);
    }

    /** Not solved after all: back to who solved it, not to who tested it. The deadline stays: time went on. */
    private void openAgain(String text) {
        if (clean(text) == null) {
            throw DeskErrors.invalid("Say what is still wrong, in up to " + TicketEvent.MAX_NOTE + " characters.").toException();
        }
        assignedTo = resolvedBy;
        resolution = null;
        resolvedAt = null;
        resolvedBy = null;
        resolveMinutes = null;
        reopenCount++;
    }

    public TicketComment comment(String text, String by, OffsetDateTime now, WorkingCalendar calendar) {
        checkNotClosed();
        if (DeskErrors.unfitText(text, MAX_TEXT)) {
            throw DeskErrors.invalid("A comment has 1 to " + MAX_TEXT + " characters.").toException();
        }
        var comment = new TicketComment(this, text.strip(), by, now);
        comments.add(comment);
        if (by.equals(assignedTo) && isOpen()) {
            answer(by, now, calendar);
        }
        log(TicketEventKind.Commented, by, now, null, null, cut(comment.getBody()));
        return comment;
    }

    /** It disappears from every list; its events, comments and files stay. A solved one stays: it counts in the figures of whoever solved it. */
    public void delete(String by, OffsetDateTime now) {
        if (!mayDelete()) {
            throw AuditErrors.NOT_OWNER.toException();
        }
        checkOpen();
        log(TicketEventKind.Deleted, by, now, null, null, null);
        hide();
    }

    public TicketFile addFile(UUID fileId, String fileName, String contentType, long size, UUID commentId, String by, OffsetDateTime now) {
        checkNotClosed();
        var path = fileName == null ? "" : fileName.replace('\\', '/');
        var name = path.substring(path.lastIndexOf('/') + 1).strip();
        if (name.isEmpty() || name.length() > 200 || name.chars().anyMatch(Character::isISOControl)
            || commentId != null && comments.stream().noneMatch(c -> c.getId().equals(commentId) && c.getWrittenBy().equals(by))) {
            throw DeskErrors.invalid("The file needs a name of up to 200 characters, and goes with the ticket or with your own comment.").toException();
        }
        var file = new TicketFile(fileId, this, commentId, name, contentType != null && !contentType.isEmpty() && contentType.length() <= 100 ? contentType : "application/octet-stream", size, by, now);
        files.add(file);
        log(TicketEventKind.FileAdded, by, now, null, null, name);
        return file;
    }

    public void removeFile(TicketFile file, String by, OffsetDateTime now) {
        checkNotClosed();
        files.remove(file);
        log(TicketEventKind.FileRemoved, by, now, null, null, file.getFileName());
    }

    /** What has become late since the last look; each is noted once. */
    public void checkDeadlines(String escalateTo, String by, OffsetDateTime now) {
        if (!isOpen()) {
            return;
        }
        if (answeredAt == null && answerLateAt == null && !answerBy.isAfter(now)) {
            answerLateAt = now;
            log(TicketEventKind.AnswerLate, by, now, null, null, null);
        }
        if (escalatedAt == null && !dueAt.isAfter(now)) {
            escalatedAt = now;
            log(TicketEventKind.Escalated, by, now, null, escalateTo, null);
        }
    }

    private void checkOpen() {
        if (!isOpen()) {
            throw DeskErrors.status(number, status).toException();
        }
    }

    private void checkNotClosed() {
        if (status == TicketStatus.Closed) {
            throw DeskErrors.status(number, status).toException();
        }
    }

    private void setDeadlines(SeverityLevel level, WorkingCalendar calendar, OffsetDateTime now) {
        if (!calendar.hasHours()) {
            throw DeskErrors.NO_WORKING_HOURS.toException();
        }
        severity = level.getSeverity();
        answerBy = calendar.add(openedAt, Duration.ofHours(level.getAnswerHours()));
        dueAt = calendar.add(openedAt, Duration.ofHours(level.getResolveHours()));
        // More time than before: it can become late again.
        answerLateAt = answerBy.isAfter(now) ? null : answerLateAt;
        escalatedAt = dueAt.isAfter(now) ? null : escalatedAt;
    }

    private void enter(TicketStage stage, OffsetDateTime now) {
        stageId = stage.getId();
        status = stage.status();
        stageSince = now;
    }

    private void setText(String newTitle, String newDescription) {
        if (DeskErrors.unfitText(newTitle, MAX_TITLE) || longer(newDescription, MAX_TEXT)) {
            throw DeskErrors.invalid("A ticket needs a title of up to " + MAX_TITLE + " characters; the description has up to " + MAX_TEXT + ".").toException();
        }
        title = newTitle.strip();
        description = clean(newDescription);
    }

    private void answer(String by, OffsetDateTime now, WorkingCalendar calendar) {
        if (answeredAt == null) {
            answeredAt = now;
            answeredBy = by;
            answerMinutes = minutes(calendar, now);
        }
    }

    private int minutes(WorkingCalendar calendar, OffsetDateTime now) { return (int) calendar.between(openedAt, now).toMinutes(); }

    private static String cut(String text) { return text.length() > TicketEvent.MAX_NOTE ? text.substring(0, TicketEvent.MAX_NOTE - 1) + "…" : text; }

    private void log(TicketEventKind kind, String by, OffsetDateTime now, String from, String to, String note) {
        version++;
        events.add(new TicketEvent(this, kind, by, now, from, to, note));
    }

    public List<TicketEvent> getEvents() { return Collections.unmodifiableList(events); }

    public List<TicketComment> getComments() { return Collections.unmodifiableList(comments); }

    public List<TicketFile> getFiles() { return Collections.unmodifiableList(files); }

    public String getNumber() { return number; }

    public String getTitle() { return title; }

    public String getDescription() { return description; }

    public UUID getCategoryId() { return categoryId; }

    public Severity getSeverity() { return severity; }

    public TicketStatus getStatus() { return status; }

    public UUID getStageId() { return stageId; }

    public OffsetDateTime getStageSince() { return stageSince; }

    public String getAssignedTo() { return assignedTo; }

    public OffsetDateTime getOpenedAt() { return openedAt; }

    public OffsetDateTime getAnswerBy() { return answerBy; }

    public OffsetDateTime getDueAt() { return dueAt; }

    public OffsetDateTime getAnsweredAt() { return answeredAt; }

    public String getAnsweredBy() { return answeredBy; }

    public Integer getAnswerMinutes() { return answerMinutes; }

    public OffsetDateTime getAnswerLateAt() { return answerLateAt; }

    public OffsetDateTime getEscalatedAt() { return escalatedAt; }

    public OffsetDateTime getResolvedAt() { return resolvedAt; }

    public String getResolvedBy() { return resolvedBy; }

    public String getResolution() { return resolution; }

    public Integer getResolveMinutes() { return resolveMinutes; }

    public int getReopenCount() { return reopenCount; }

    public int getVersion() { return version; }
}
