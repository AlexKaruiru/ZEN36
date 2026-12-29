package com.zen36.reporting.domain;

import com.zen36.infrastructure.auditing.AuditableEntity;
import jakarta.persistence.*;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.time.OffsetDateTime;
import java.time.ZoneOffset;
import java.util.HexFormat;
import java.util.UUID;
import org.hibernate.annotations.JdbcTypeCode;
import org.hibernate.type.SqlTypes;

/** One export, asked for or scheduled. Written once, never changed. The file itself is a ReportFile. */
@Entity
@Table(name = "report_runs", schema = "rpt")
public class ReportRun extends AuditableEntity {

    private static final int MAX_ERROR = 1000;

    @Column(name = "report_code", nullable = false, length = 100)
    private String reportCode;

    @Column(name = "format", nullable = false, length = 20)
    private String format;

    @JdbcTypeCode(SqlTypes.JSON)
    @Column(name = "parameters_json", nullable = false)
    private String parametersJson;

    @Column(name = "schedule_id")
    private UUID scheduleId;

    /** The user the report ran for (the schedule owner for scheduled runs). */
    @Column(name = "requested_by", nullable = false, length = 100)
    private String requestedBy;

    @Enumerated(EnumType.STRING)
    @Column(name = "status", nullable = false, length = 20)
    private ReportRunStatus status;

    @Column(name = "row_count", nullable = false)
    private int rowCount;

    @Column(name = "error", length = 1000)
    private String error;

    @Column(name = "file_name", length = 200)
    private String fileName;

    @Column(name = "content_type", length = 100)
    private String contentType;

    @Column(name = "size_bytes", nullable = false)
    private int sizeBytes;

    @JdbcTypeCode(SqlTypes.CHAR)
    @Column(name = "sha256", length = 64)
    private String sha256;

    @Column(name = "started_at", nullable = false)
    private OffsetDateTime startedAt;

    @Column(name = "finished_at", nullable = false)
    private OffsetDateTime finishedAt;

    protected ReportRun() { }

    /** What was asked for. requestedBy: the user it ran for; the owner of the schedule when scheduled. */
    public record Request(String reportCode, String format, String parametersJson, UUID scheduleId, String requestedBy, OffsetDateTime startedAt) { }

    private ReportRun(Request r, ReportRunStatus status) {
        this.reportCode = r.reportCode();
        this.format = r.format();
        this.parametersJson = r.parametersJson();
        this.scheduleId = r.scheduleId();
        this.requestedBy = r.requestedBy();
        this.startedAt = r.startedAt();
        this.status = status;
        this.finishedAt = OffsetDateTime.now(ZoneOffset.UTC);
    }

    public static ReportRun succeeded(Request r, int rowCount, String fileName, String contentType, byte[] content) {
        var run = new ReportRun(r, ReportRunStatus.Succeeded);
        run.rowCount = rowCount;
        run.fileName = fileName;
        run.contentType = contentType;
        run.sizeBytes = content.length;
        try {
            run.sha256 = HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(content));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
        return run;
    }

    public static ReportRun failed(Request r, String error) {
        var run = new ReportRun(r, ReportRunStatus.Failed);
        run.error = error.length() > MAX_ERROR ? error.substring(0, MAX_ERROR) : error;
        return run;
    }

    public String getReportCode() { return reportCode; }

    public String getFormat() { return format; }

    public String getParametersJson() { return parametersJson; }

    public UUID getScheduleId() { return scheduleId; }

    public String getRequestedBy() { return requestedBy; }

    public ReportRunStatus getStatus() { return status; }

    public int getRowCount() { return rowCount; }

    public String getError() { return error; }

    public String getFileName() { return fileName; }

    public String getContentType() { return contentType; }

    public int getSizeBytes() { return sizeBytes; }

    public String getSha256() { return sha256; }

    public OffsetDateTime getStartedAt() { return startedAt; }

    public OffsetDateTime getFinishedAt() { return finishedAt; }
}
