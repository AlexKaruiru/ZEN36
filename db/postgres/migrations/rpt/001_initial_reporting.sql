-- InitialReporting (rpt). Generated from the EF model on 2026-12-21; reviewed by: Claude (new schema, no existing rows)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'rpt') THEN
        CREATE SCHEMA rpt;
    END IF;
END $EF$;

CREATE TABLE rpt.audit_log (
    id uuid NOT NULL,
    entity_type character varying(100) NOT NULL,
    entity_id uuid NOT NULL,
    action character varying(20) NOT NULL,
    changed_by character varying(100) NOT NULL,
    changed_at timestamp with time zone NOT NULL,
    old_values jsonb,
    new_values jsonb,
    trace_id character varying(64),
    CONSTRAINT pk_audit_log PRIMARY KEY (id)
);

CREATE TABLE rpt.report_runs (
    id uuid NOT NULL,
    report_code character varying(100) NOT NULL,
    format character varying(20) NOT NULL,
    parameters_json jsonb NOT NULL,
    schedule_id uuid,
    requested_by character varying(100) NOT NULL,
    status character varying(20) NOT NULL,
    row_count integer NOT NULL,
    error character varying(1000),
    file_name character varying(200),
    content_type character varying(100),
    size_bytes integer NOT NULL,
    sha256 character(64),
    started_at timestamp with time zone NOT NULL,
    finished_at timestamp with time zone NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_report_runs PRIMARY KEY (id)
);

CREATE TABLE rpt.report_schedules (
    id uuid NOT NULL,
    name character varying(100) NOT NULL,
    report_code character varying(100) NOT NULL,
    format character varying(20) NOT NULL,
    parameters_json jsonb NOT NULL,
    frequency character varying(20) NOT NULL,
    time_of_day_utc time without time zone NOT NULL,
    day_of_week character varying(20),
    day_of_month integer,
    owner character varying(100) NOT NULL,
    is_active boolean NOT NULL,
    next_run_at timestamp with time zone NOT NULL,
    last_run_at timestamp with time zone,
    last_run_id uuid,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_report_schedules PRIMARY KEY (id),
    CONSTRAINT ck_report_schedules_day CHECK ((frequency <> 'Weekly' OR day_of_week IS NOT NULL) AND (frequency <> 'Monthly' OR day_of_month BETWEEN 1 AND 28))
);

CREATE TABLE rpt.report_files (
    run_id uuid NOT NULL,
    content bytea NOT NULL,
    CONSTRAINT pk_report_files PRIMARY KEY (run_id),
    CONSTRAINT fk_report_files_runs_run_id FOREIGN KEY (run_id) REFERENCES rpt.report_runs (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON rpt.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON rpt.audit_log (entity_type, entity_id);

CREATE INDEX ix_report_runs_report_code_started_at ON rpt.report_runs (report_code, started_at);

CREATE INDEX ix_report_runs_requested_by_started_at ON rpt.report_runs (requested_by, started_at);

CREATE INDEX ix_report_runs_schedule_id ON rpt.report_runs (schedule_id);

CREATE INDEX ix_report_schedules_is_active_next_run_at ON rpt.report_schedules (is_active, next_run_at);

CREATE INDEX ix_report_schedules_owner ON rpt.report_schedules (owner);
