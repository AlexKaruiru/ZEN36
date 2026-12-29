-- InitialClients (clients). Generated from the EF model on 2026-12-29; reviewed by: Claude (new schema, nothing to convert)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'clients') THEN
        CREATE SCHEMA clients;
    END IF;
END $EF$;

CREATE TABLE clients.audit_log (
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

CREATE TABLE clients.clients (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    stage character varying(20) NOT NULL,
    version integer NOT NULL,
    setup_json jsonb NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_clients PRIMARY KEY (id)
);

CREATE TABLE clients.client_versions (
    id uuid NOT NULL,
    client_id uuid NOT NULL,
    number integer NOT NULL,
    name character varying(200) NOT NULL,
    stage character varying(20) NOT NULL,
    setup_json jsonb NOT NULL,
    note character varying(500),
    saved_by character varying(100) NOT NULL,
    saved_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_client_versions PRIMARY KEY (id),
    CONSTRAINT fk_client_versions_clients_client_id FOREIGN KEY (client_id) REFERENCES clients.clients (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON clients.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON clients.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_client_versions_client_id_number ON clients.client_versions (client_id, number);

CREATE UNIQUE INDEX ix_clients_code ON clients.clients (code);
