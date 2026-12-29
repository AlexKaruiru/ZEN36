package com.zen36.reporting.domain;

import jakarta.persistence.*;
import jakarta.persistence.Id;
import java.util.UUID;

/** The bytes of a run, kept apart so that lists never load them. */
@Entity
@Table(name = "report_files", schema = "rpt")
public class ReportFile {

    @Id
    @Column(name = "run_id")
    private UUID runId;

    @Column(name = "content", nullable = false)
    private byte[] content;

    protected ReportFile() { }

    public ReportFile(ReportRun run, byte[] content) {
        this.runId = run.getId();
        this.content = content.clone();
    }

    public byte[] getContent() { return content.clone(); }
}
