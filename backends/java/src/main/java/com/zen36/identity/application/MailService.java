package com.zen36.identity.application;

import com.zen36.identity.domain.AppUser;
import com.zen36.identity.domain.IdentityErrors;
import com.zen36.identity.domain.MailMessage;
import com.zen36.identity.domain.OrgUnit;
import com.zen36.infrastructure.persistence.Store;
import com.zen36.infrastructure.security.CurrentUser;
import com.zen36.infrastructure.settings.Live;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.time.format.DateTimeFormatter;
import java.util.Base64;
import java.util.List;
import java.util.UUID;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Papers sent by e-mail. The PDF comes from the browser, which made the preview; it is kept with the message. */
@Service
@Transactional
public class MailService {

    public static final String SEE_ALL = "core.mail.view";

    public record MailDto(UUID id, String to, String subject, String body, String reference, String fileName, MailMessage.Status status, int attempts, String lastError,
                          String createdBy, OffsetDateTime createdAt, OffsetDateTime sentAt) { }

    /** toFolder: a test installation that writes messages to a folder; nobody receives them. */
    public record MailSetupDto(boolean ready, boolean toFolder, String from, String onlyTo) { }

    private final Store store;
    private final JdbcClient jdbc;
    private final Live<MailOptions> options;

    MailService(Store store, JdbcClient jdbc, Live<MailOptions> options) {
        this.store = store;
        this.jdbc = jdbc;
        this.options = options;
    }

    public MailSetupDto setup() {
        var o = options.get();
        return new MailSetupDto(o.isReady(), o.isReady(), o.isReady() ? o.from() : null, null);
    }

    public MailDto send(String to, String subject, String body, String reference, String fileName, byte[] file) {
        if (!options.get().isReady()) {
            throw IdentityErrors.MAIL_NOT_SET_UP.toException();
        }
        // Answers go to the person who sent it, not to the address of the system.
        var sender = store.first(AppUser.class, "select u from AppUser u where u.userName = ?1", CurrentUser.userName().toLowerCase());
        var message = MailMessage.create(to, subject, body, reference, fileName, file, sender == null ? null : sender.getEmail(), now());
        store.add(message);
        store.flush();
        return dto(message);
    }

    /** Without the files. A user without core.mail.view sees only what they sent. */
    @Transactional(readOnly = true)
    public List<MailDto> list(String reference, Integer take) {
        var limit = Math.clamp(take == null ? 200 : take, 1, 500);
        return store.top(MailDto.class, limit, "select new com.zen36.identity.application.MailService$MailDto(m.id, m.to, m.subject, m.body, m.reference, m.fileName, m.status, m.attempts,"
            + " m.lastError, m.createdBy, m.createdAt, m.sentAt) from MailMessage m where (?1 = '' or m.reference = ?1) and (?2 = '' or m.createdBy = ?2) order by m.createdAt desc",
            reference == null ? "" : reference.trim(), seesAll() ? "" : CurrentUser.userName());
    }

    public MailMessage get(UUID id) {
        var message = store.find(MailMessage.class, id);
        if (message == null || (!seesAll() && !message.getCreatedBy().equals(CurrentUser.userName()))) {
            throw IdentityErrors.mailNotFound(id).toException();
        }
        return message;
    }

    public MailDto retry(UUID id) {
        var message = get(id);
        message.retry(now());
        store.flush();
        return dto(message);
    }

    /** Reserves one message that is due for five minutes; null when there is none. Two copies of the server never take the same one. */
    public UUID claim() {
        return !options.get().isReady() ? null : jdbc.sql("UPDATE iam.mail_messages SET next_attempt_at = ?, attempts = attempts + 1 WHERE id = ("
            + "SELECT id FROM iam.mail_messages WHERE status = 'Queued' AND next_attempt_at <= ? ORDER BY next_attempt_at LIMIT 1 FOR UPDATE SKIP LOCKED) RETURNING id").params(now().plusMinutes(5), now()).query(UUID.class).optional().orElse(null);
    }

    /** When the server stops between sending and saving, the message goes out again after the reservation: better twice than never. */
    public void sendClaimed(UUID id) {
        var message = store.lock(MailMessage.class, id);
        var o = options.get();
        try {
            var company = store.first(OrgUnit.class, "select u from OrgUnit u where u.kind = ?1", OrgUnit.Kind.Company);
            var folder = Path.of(o.pickupFolder()).toAbsolutePath();
            Files.createDirectories(folder);
            Files.writeString(folder.resolve(id + ".eml"), eml(message, o.from(), company == null ? null : company.getName()), StandardCharsets.US_ASCII);
            message.markSent(now());
        } catch (IOException | RuntimeException e) {
            message.markFailed(e.getClass().getSimpleName() + ": " + e.getMessage(), false, o.maxAttempts(), now());
        }
        store.flush();
    }

    /** The message as a mail program opens it. Everything that is not plain ASCII is encoded. */
    static String eml(MailMessage m, String from, String fromName) {
        var mime = Base64.getMimeEncoder(76, "\r\n".getBytes(StandardCharsets.US_ASCII));
        var boundary = "zen36-" + m.getId();
        var text = "Content-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n" + mime.encodeToString(m.getBody().getBytes(StandardCharsets.UTF_8)) + "\r\n";
        var head = "From: " + (fromName == null ? from : word(fromName) + " <" + from + ">") + "\r\nTo: " + m.getTo() + "\r\n"
            + (m.getReplyTo() == null ? "" : "Reply-To: " + m.getReplyTo() + "\r\n") + "Subject: " + word(m.getSubject()) + "\r\nDate: "
            + DateTimeFormatter.RFC_1123_DATE_TIME.format(now()) + "\r\nMIME-Version: 1.0\r\n";
        if (m.getFile() == null) {
            return head + text;
        }
        var name = word(m.getFileName());
        return head + "Content-Type: multipart/mixed; boundary=\"" + boundary + "\"\r\n\r\n--" + boundary + "\r\n" + text + "--" + boundary
            + "\r\nContent-Type: application/pdf; name=\"" + name + "\"\r\nContent-Disposition: attachment; filename=\"" + name + "\"\r\nContent-Transfer-Encoding: base64\r\n\r\n"
            + mime.encodeToString(m.getFile()) + "\r\n--" + boundary + "--\r\n";
    }

    /** RFC 2047, in pieces of at most 75 characters that never cut a letter in two. */
    private static String word(String text) {
        if (text.matches("[A-Za-z0-9 ._/-]*")) {
            return text;
        }
        var words = new java.util.ArrayList<String>();
        var piece = new StringBuilder();
        text.codePoints().forEach(c -> {
            piece.appendCodePoint(c);
            if (piece.toString().getBytes(StandardCharsets.UTF_8).length > 40) {
                words.add(encoded(piece));
                piece.setLength(0);
            }
        });
        if (!piece.isEmpty()) {
            words.add(encoded(piece));
        }
        return String.join("\r\n ", words);
    }

    private static String encoded(CharSequence piece) { return "=?utf-8?B?" + Base64.getEncoder().encodeToString(piece.toString().getBytes(StandardCharsets.UTF_8)) + "?="; }

    private static boolean seesAll() { return CurrentUser.get().has(SEE_ALL); }

    private static OffsetDateTime now() { return OffsetDateTime.now(ZoneOffset.UTC); }

    private static MailDto dto(MailMessage m) {
        return new MailDto(m.getId(), m.getTo(), m.getSubject(), m.getBody(), m.getReference(), m.getFileName(), m.getStatus(), m.getAttempts(), m.getLastError(), m.getCreatedBy(),
            m.getCreatedAt(), m.getSentAt());
    }
}
