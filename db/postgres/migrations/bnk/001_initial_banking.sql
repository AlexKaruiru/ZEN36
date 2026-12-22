-- InitialBanking (bnk). Generated from the EF model on 2026-12-22; reviewed by: Claude (new schema; one open access request per staff member as a partial unique index)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'bnk') THEN
        CREATE SCHEMA bnk;
    END IF;
END $EF$;

CREATE TABLE bnk.access_requests (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    kind integer NOT NULL,
    reason integer NOT NULL,
    staff_code character varying(30) NOT NULL,
    name character varying(200) NOT NULL,
    core_branch_code character varying(20) NOT NULL,
    roles character varying(700) NOT NULL,
    note character varying(300),
    status integer NOT NULL,
    requested_by character varying(100) NOT NULL,
    approved_by character varying(100),
    attempts integer NOT NULL,
    last_error character varying(500),
    core_user_id character varying(50),
    completed_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_access_requests PRIMARY KEY (id)
);

CREATE TABLE bnk.audit_log (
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

CREATE TABLE bnk.branch_maps (
    id uuid NOT NULL,
    org_unit_code character varying(30) NOT NULL,
    core_branch_code character varying(20) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_branch_maps PRIMARY KEY (id)
);

CREATE TABLE bnk.core_users (
    id uuid NOT NULL,
    staff_code character varying(30) NOT NULL,
    name character varying(200) NOT NULL,
    core_user_id character varying(50) NOT NULL,
    core_branch_code character varying(20) NOT NULL,
    roles character varying(700) NOT NULL,
    status integer NOT NULL,
    disabled_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_core_users PRIMARY KEY (id)
);

CREATE TABLE bnk.gl_batches (
    id uuid NOT NULL,
    business_date date NOT NULL,
    status integer NOT NULL,
    journal_number bigint,
    posted_by character varying(100),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_gl_batches PRIMARY KEY (id)
);

CREATE TABLE bnk.gl_maps (
    id uuid NOT NULL,
    core_account character varying(40) NOT NULL,
    account_code character varying(20) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_gl_maps PRIMARY KEY (id)
);

CREATE TABLE bnk.role_maps (
    id uuid NOT NULL,
    job_title character varying(100) NOT NULL,
    department character varying(100),
    roles character varying(700) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_role_maps PRIMARY KEY (id)
);

CREATE TABLE bnk.gl_lines (
    id uuid NOT NULL,
    batch_id uuid NOT NULL,
    core_account character varying(40) NOT NULL,
    name character varying(200),
    debit numeric(19,2) NOT NULL,
    credit numeric(19,2) NOT NULL,
    CONSTRAINT pk_gl_lines PRIMARY KEY (id),
    CONSTRAINT ck_gl_lines_amounts CHECK (debit >= 0 AND credit >= 0 AND debit + credit > 0),
    CONSTRAINT fk_gl_lines_gl_batches_batch_id FOREIGN KEY (batch_id) REFERENCES bnk.gl_batches (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_access_requests_number ON bnk.access_requests (number);

CREATE INDEX ix_access_requests_status_created_at ON bnk.access_requests (status, created_at);

CREATE UNIQUE INDEX ux_access_requests_one_open ON bnk.access_requests (staff_code) WHERE status IN (1, 2, 4);

CREATE INDEX ix_audit_log_changed_at ON bnk.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON bnk.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_branch_maps_org_unit_code ON bnk.branch_maps (org_unit_code);

CREATE UNIQUE INDEX ix_core_users_core_user_id ON bnk.core_users (core_user_id);

CREATE UNIQUE INDEX ix_core_users_staff_code ON bnk.core_users (staff_code);

CREATE UNIQUE INDEX ix_gl_batches_business_date ON bnk.gl_batches (business_date);

CREATE INDEX ix_gl_lines_batch_id_core_account ON bnk.gl_lines (batch_id, core_account);

CREATE UNIQUE INDEX ix_gl_maps_core_account ON bnk.gl_maps (core_account);

CREATE UNIQUE INDEX ix_role_maps_job_title_department ON bnk.role_maps (job_title, department) NULLS NOT DISTINCT;
