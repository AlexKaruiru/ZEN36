package com.zen36.identity.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Table;
import java.time.OffsetDateTime;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;

/** One e-mail, kept as it was sent. "Sent" means that the mail server (or folder) took it, not that anybody read it. */
@Entity
@Table(name = "mail_messages", schema = "iam")
public class MailMessage extends AuditableEntity {

    public enum Status { Queued, Sent, Failed }

    public static final int MAX_SUBJECT = 200;
    public static final int MAX_BODY = 5000;
    private static final int MAX_RECIPIENTS = 10;
    private static final int MAX_FILE_NAME = 150;
    private static final int MAX_FILE = 5 * 1024 * 1024;

    /** Separated by ", ". */
    @Column(name = "recipients", nullable = false, length = 1000)
    private String to;

    @Column(name = "reply_to", length = 200)
    private String replyTo;

    @Column(name = "subject", nullable = false, length = 200)
    private String subject;

    @Column(name = "body", nullable = false, length = 5000)
    private String body;

    /** The number of the document it is about, to find what was sent for it. */
    @Column(name = "reference", length = 100)
    private String reference;

    @Column(name = "file_name", length = 150)
    private String fileName;

    @Column(name = "file")
    private byte[] file;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private Status status;

    @Column(name = "attempts", nullable = false)
    private int attempts;

    @Column(name = "next_attempt_at", nullable = false)
    private OffsetDateTime nextAttemptAt;

    @Column(name = "last_error", length = 500)
    private String lastError;

    @Column(name = "sent_at")
    private OffsetDateTime sentAt;

    protected MailMessage() { }

    /** A paper as PDF. */
    public static MailMessage create(String to, String subject, String body, String reference, String fileName, byte[] file, String replyTo, OffsetDateTime now) {
        var recipients = new LinkedHashMap<String, String>();
        Arrays.stream((to == null ? "" : to).split("[,;\n]")).map(String::trim).filter(a -> !a.isEmpty()).forEach(a -> recipients.putIfAbsent(a.toLowerCase(), a));
        if (recipients.isEmpty() || recipients.size() > MAX_RECIPIENTS) {
            throw IdentityErrors.mailInvalid("Give 1 to " + MAX_RECIPIENTS + " e-mail addresses.").toException();
        }
        recipients.values().stream().filter(a -> !isAddress(a)).findFirst().ifPresent(a -> {
            throw IdentityErrors.mailInvalid("'" + a + "' is not an e-mail address.").toException();
        });
        var joined = String.join(", ", recipients.values());
        var s = subject == null ? "" : subject.trim();
        var b = body == null ? "" : body.trim();
        var r = reference == null || reference.isBlank() ? null : reference.trim();
        if (joined.length() > 1000 || s.isEmpty() || s.length() > MAX_SUBJECT || b.isEmpty() || b.length() > MAX_BODY || (r != null && r.length() > 100)) {
            throw IdentityErrors.mailInvalid("Give a subject of up to " + MAX_SUBJECT + " characters and a message of up to " + MAX_BODY + ".").toException();
        }
        if (s.chars().anyMatch(Character::isISOControl)) {
            throw IdentityErrors.mailInvalid("The subject must be one line.").toException();
        }
        if (file.length > MAX_FILE || !new String(file, 0, Math.min(5, file.length), java.nio.charset.StandardCharsets.ISO_8859_1).equals("%PDF-")) {
            throw IdentityErrors.mailInvalid("Attach one PDF of up to " + MAX_FILE / 1024 / 1024 + " MB.").toException();
        }
        var name = (fileName == null ? "" : fileName).replaceAll("[^\\p{L}\\p{Nd}._ -]", "").replaceAll("(?i)\\.pdf$", "").replaceAll("^[ .]+|[ .]+$", "");
        var message = notice(joined, s, b, now);
        message.reference = r;
        message.file = file;
        message.fileName = (name.isEmpty() ? "document" : name.substring(0, Math.min(name.length(), MAX_FILE_NAME - 4))) + ".pdf";
        message.replyTo = replyTo != null && isAddress(replyTo) ? replyTo : null;
        return message;
    }

    /** From the system itself, to one person. */
    public static MailMessage notice(String to, String subject, String body, OffsetDateTime now) {
        var message = new MailMessage();
        message.to = to;
        message.subject = subject;
        message.body = body;
        message.status = Status.Queued;
        message.nextAttemptAt = now;
        return message;
    }

    public void markSent(OffsetDateTime now) {
        status = Status.Sent;
        sentAt = now;
        lastError = null;
    }

    /** Tries again after 1, 5, 25, ... minutes until maxAttempts; at once at the end when the address was refused. */
    public void markFailed(String error, boolean last, int maxAttempts, OffsetDateTime now) {
        var text = error == null ? "Unknown error." : error;
        lastError = text.length() > 500 ? text.substring(0, 500) : text;
        status = last || attempts >= maxAttempts ? Status.Failed : Status.Queued;
        nextAttemptAt = now.plusMinutes((long) Math.pow(5, Math.clamp(attempts - 1, 0, 4)));
    }

    public void retry(OffsetDateTime now) {
        if (status != Status.Failed) {
            throw IdentityErrors.MAIL_NOT_FAILED.toException();
        }
        status = Status.Queued;
        attempts = 0;
        nextAttemptAt = now;
    }

    /** A bare address: "Ann <ann@x.com>" is refused. */
    public static boolean isAddress(String value) {
        return value != null && value.length() <= 200 && value.matches("[^@\\s,;:<>()\"\\[\\]\\\\\\p{Cntrl}]+@[^@\\s,;:<>()\"\\[\\]\\\\.\\p{Cntrl}]+(\\.[^@\\s,;:<>()\"\\[\\]\\\\.\\p{Cntrl}]+)+");
    }

    public List<String> recipients() { return List.of(to.split(", ")); }
    public String getTo() { return to; }
    public String getReplyTo() { return replyTo; }
    public String getSubject() { return subject; }
    public String getBody() { return body; }
    public String getReference() { return reference; }
    public String getFileName() { return fileName; }
    public byte[] getFile() { return file; }
    public Status getStatus() { return status; }
    public int getAttempts() { return attempts; }
    public String getLastError() { return lastError; }
    public OffsetDateTime getSentAt() { return sentAt; }
}
