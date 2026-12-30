package com.zen36.identity.domain;

import com.zen36.infrastructure.api.RowImport;
import com.zen36.sharedkernel.Ids;
import jakarta.persistence.Column;
import jakarta.persistence.Entity;
import jakarta.persistence.EnumType;
import jakarta.persistence.Enumerated;
import jakarta.persistence.Id;
import jakarta.persistence.Table;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.time.OffsetDateTime;
import java.util.HexFormat;
import java.util.List;
import java.util.UUID;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;
import tools.jackson.core.type.TypeReference;
import tools.jackson.databind.json.JsonMapper;

/** One call to a webhook. What was sent is kept only while it can still be of use. As ImportDelivery in .NET. */
// Not yet: old rows are never cleaned up.
@Entity
@Table(name = "import_deliveries", schema = "iam")
public class ImportDelivery {

    public static final int MAX_BODY = 1_048_576;
    private static final int MAX_PROBLEMS = 50;
    private static final int CUT_OFF_MINUTES = 5;

    /** Received: being worked on, or cut off while it was. Refused: waits for a person, who tries again or dismisses it. */
    public enum Status { Received, Saved, Refused, Dismissed }

    @Id
    @Column(name = "id", nullable = false)
    private UUID id = Ids.newId();

    @Column(name = "hook_id", nullable = false)
    private UUID hookId;

    /** The sender's own key, or the hash of the body. */
    @Column(name = "delivery_key", nullable = false, length = 100)
    private String deliveryKey;

    @Column(name = "received_at", nullable = false)
    private OffsetDateTime receivedAt;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private Status status;

    @Column(name = "rows", nullable = false)
    private int rows;

    @Column(name = "body", columnDefinition = "text")
    private String body;

    @JdbcTypeCode(SqlTypes.JSON)
    @Column(name = "problems", nullable = false)
    private String problemsJson = "[]";

    @Column(name = "tries", nullable = false)
    private int tries;

    @Column(name = "tried_at", nullable = false)
    private OffsetDateTime triedAt;

    @Column(name = "handled_by", length = 100)
    private String handledBy;

    @Column(name = "handled_at")
    private OffsetDateTime handledAt;

    protected ImportDelivery() { }

    public ImportDelivery(UUID hookId, String deliveryKey, String body, OffsetDateTime now) {
        this.hookId = hookId;
        this.deliveryKey = deliveryKey;
        receivedAt = now;
        start(body, now);
    }

    public static String keyOf(String idempotencyKey, String body) {
        if (idempotencyKey != null && !idempotencyKey.isBlank()) {
            return idempotencyKey.trim();
        }
        try {
            return "sha256:" + HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(body.getBytes(StandardCharsets.UTF_8)));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    public boolean waits(OffsetDateTime now) { return status == Status.Refused || status == Status.Received && triedAt.plusMinutes(CUT_OFF_MINUTES).isBefore(now); }

    public final void start(String sent, OffsetDateTime now) {
        body = sent;
        status = Status.Received;
        triedAt = now;
        tries++;
    }

    public void finish(int count, List<RowImport.Problem> problems) {
        rows = count;
        problemsJson = JsonMapper.shared().writeValueAsString(problems.stream().limit(MAX_PROBLEMS).toList());
        status = problems.isEmpty() ? Status.Saved : Status.Refused;
        body = problems.isEmpty() ? null : body;
    }

    public void dismiss() {
        status = Status.Dismissed;
        body = null;
    }

    public void handledByPerson(String by, OffsetDateTime now) {
        handledBy = by;
        handledAt = now;
    }

    public UUID getId() { return id; }
    public UUID getHookId() { return hookId; }
    public OffsetDateTime getReceivedAt() { return receivedAt; }
    public Status getStatus() { return status; }
    public int getRows() { return rows; }
    public String getBody() { return body; }
    public List<RowImport.Problem> problems() { return JsonMapper.shared().readValue(problemsJson, new TypeReference<List<RowImport.Problem>>() { }); }
    public int getTries() { return tries; }
    public String getHandledBy() { return handledBy; }
    public OffsetDateTime getHandledAt() { return handledAt; }
}
