-- InitialDesk (desk). Generated from the EF model on 2026-12-28; reviewed by: Claude (new schema, nothing to convert)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'desk') THEN
        CREATE SCHEMA desk;
    END IF;
END $EF$;

CREATE SEQUENCE desk.ticket_numbers START WITH 1 INCREMENT BY 1 NO CYCLE;

CREATE TABLE desk.audit_log (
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

CREATE TABLE desk.categories (
    id uuid NOT NULL,
    name character varying(100) NOT NULL,
    escalate_to character varying(100) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_categories PRIMARY KEY (id)
);

CREATE TABLE desk.closed_days (
    id uuid NOT NULL,
    date date NOT NULL,
    name character varying(100) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_closed_days PRIMARY KEY (id)
);

CREATE TABLE desk.severity_levels (
    id uuid NOT NULL,
    severity character varying(20) NOT NULL,
    meaning character varying(300) NOT NULL,
    answer_hours integer NOT NULL,
    resolve_hours integer NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_severity_levels PRIMARY KEY (id),
    CONSTRAINT ck_severity_levels_hours CHECK (answer_hours >= 1 AND resolve_hours >= answer_hours)
);

CREATE TABLE desk.working_days (
    id uuid NOT NULL,
    day character varying(10) NOT NULL,
    from_time time without time zone,
    to_time time without time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_working_days PRIMARY KEY (id),
    CONSTRAINT ck_working_days_times CHECK ((from_time IS NULL AND to_time IS NULL) OR from_time < to_time)
);

CREATE TABLE desk.tickets (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    title character varying(200) NOT NULL,
    description character varying(5000),
    category_id uuid NOT NULL,
    severity character varying(20) NOT NULL,
    status character varying(20) NOT NULL,
    assigned_to character varying(100),
    opened_at timestamp with time zone NOT NULL,
    answer_by timestamp with time zone NOT NULL,
    due_at timestamp with time zone NOT NULL,
    answered_at timestamp with time zone,
    answered_by character varying(100),
    answer_minutes integer,
    answer_late_at timestamp with time zone,
    escalated_at timestamp with time zone,
    resolved_at timestamp with time zone,
    resolved_by character varying(100),
    resolution character varying(5000),
    resolve_minutes integer,
    reopen_count integer NOT NULL,
    version integer NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    CONSTRAINT pk_tickets PRIMARY KEY (id),
    CONSTRAINT fk_tickets_categories_category_id FOREIGN KEY (category_id) REFERENCES desk.categories (id) ON DELETE RESTRICT
);

CREATE TABLE desk.ticket_comments (
    id uuid NOT NULL,
    ticket_id uuid NOT NULL,
    body character varying(5000) NOT NULL,
    written_by character varying(100) NOT NULL,
    written_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_ticket_comments PRIMARY KEY (id),
    CONSTRAINT fk_ticket_comments_ticket_ticket_id FOREIGN KEY (ticket_id) REFERENCES desk.tickets (id) ON DELETE RESTRICT
);

CREATE TABLE desk.ticket_events (
    id uuid NOT NULL,
    ticket_id uuid NOT NULL,
    kind character varying(20) NOT NULL,
    done_by character varying(100) NOT NULL,
    done_at timestamp with time zone NOT NULL,
    from_value character varying(100),
    to_value character varying(100),
    note character varying(500),
    CONSTRAINT pk_ticket_events PRIMARY KEY (id),
    CONSTRAINT fk_ticket_events_tickets_ticket_id FOREIGN KEY (ticket_id) REFERENCES desk.tickets (id) ON DELETE RESTRICT
);

CREATE TABLE desk.ticket_files (
    id uuid NOT NULL,
    ticket_id uuid NOT NULL,
    comment_id uuid,
    file_name character varying(200) NOT NULL,
    content_type character varying(100) NOT NULL,
    size_bytes bigint NOT NULL,
    added_by character varying(100) NOT NULL,
    added_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_ticket_files PRIMARY KEY (id),
    CONSTRAINT fk_ticket_files_ticket_comments_comment_id FOREIGN KEY (comment_id) REFERENCES desk.ticket_comments (id) ON DELETE RESTRICT,
    CONSTRAINT fk_ticket_files_tickets_ticket_id FOREIGN KEY (ticket_id) REFERENCES desk.tickets (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON desk.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON desk.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_categories_name ON desk.categories (name);

CREATE INDEX ix_closed_days_date ON desk.closed_days (date);

CREATE UNIQUE INDEX ix_severity_levels_severity ON desk.severity_levels (severity);

CREATE INDEX ix_ticket_comments_ticket_id ON desk.ticket_comments (ticket_id);

CREATE INDEX ix_ticket_events_done_at ON desk.ticket_events (done_at);

CREATE INDEX ix_ticket_events_ticket_id ON desk.ticket_events (ticket_id);

CREATE INDEX ix_ticket_events_to_value ON desk.ticket_events (to_value);

CREATE INDEX ix_ticket_files_comment_id ON desk.ticket_files (comment_id);

CREATE INDEX ix_ticket_files_ticket_id ON desk.ticket_files (ticket_id);

CREATE INDEX ix_tickets_assigned_to ON desk.tickets (assigned_to);

CREATE INDEX ix_tickets_category_id ON desk.tickets (category_id);

CREATE INDEX ix_tickets_created_by ON desk.tickets (created_by);

CREATE INDEX ix_tickets_due_at ON desk.tickets (due_at) WHERE resolved_at IS NULL;

CREATE UNIQUE INDEX ix_tickets_number ON desk.tickets (number);

CREATE INDEX ix_tickets_opened_at ON desk.tickets (opened_at);

CREATE INDEX ix_tickets_resolved_at ON desk.tickets (resolved_at);

CREATE UNIQUE INDEX ix_working_days_day ON desk.working_days (day);
