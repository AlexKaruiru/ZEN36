-- InitialEdms (edms). Generated from the EF model on 2026-12-19; reviewed by: Claude (new edms schema, 6 tables incl. audit_log, no data)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'edms') THEN
        CREATE SCHEMA edms;
    END IF;
END $EF$;

CREATE TABLE edms.audit_log (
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

CREATE TABLE edms.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE edms.folders (
    id uuid NOT NULL,
    parent_id uuid,
    name character varying(200) NOT NULL,
    path character varying(1000) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_folders PRIMARY KEY (id),
    CONSTRAINT fk_folders_folders_parent_id FOREIGN KEY (parent_id) REFERENCES edms.folders (id) ON DELETE RESTRICT
);

CREATE TABLE edms.documents (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    title character varying(200) NOT NULL,
    folder_id uuid,
    category character varying(50),
    tags text[] NOT NULL,
    retain_until date,
    legal_hold boolean NOT NULL,
    archived_at timestamp with time zone,
    current_version integer NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_documents PRIMARY KEY (id),
    CONSTRAINT ck_documents_version CHECK (current_version >= 1),
    CONSTRAINT fk_documents_folders_folder_id FOREIGN KEY (folder_id) REFERENCES edms.folders (id) ON DELETE RESTRICT
);

CREATE TABLE edms.document_links (
    id uuid NOT NULL,
    document_id uuid NOT NULL,
    module character varying(20) NOT NULL,
    record_type character varying(50) NOT NULL,
    record_id character varying(100) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_document_links PRIMARY KEY (id),
    CONSTRAINT fk_document_links_documents_document_id FOREIGN KEY (document_id) REFERENCES edms.documents (id) ON DELETE CASCADE
);

CREATE TABLE edms.document_versions (
    id uuid NOT NULL,
    document_id uuid NOT NULL,
    version_no integer NOT NULL,
    file_name character varying(255) NOT NULL,
    content_type character varying(100) NOT NULL,
    size_bytes bigint NOT NULL,
    sha256 character(64) NOT NULL,
    comment character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_document_versions PRIMARY KEY (id),
    CONSTRAINT ck_document_versions_file CHECK (size_bytes > 0 AND length(sha256) = 64),
    CONSTRAINT fk_document_versions_documents_document_id FOREIGN KEY (document_id) REFERENCES edms.documents (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON edms.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON edms.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_document_links_document_id_module_record_type_record_id ON edms.document_links (document_id, module, record_type, record_id);

CREATE INDEX ix_document_links_module_record_type_record_id ON edms.document_links (module, record_type, record_id);

CREATE UNIQUE INDEX ix_document_versions_document_id_version_no ON edms.document_versions (document_id, version_no);

CREATE INDEX ix_document_versions_sha256 ON edms.document_versions (sha256);

CREATE INDEX ix_documents_folder_id ON edms.documents (folder_id);

CREATE UNIQUE INDEX ix_documents_number ON edms.documents (number);

CREATE INDEX ix_documents_tags ON edms.documents USING gin (tags);

CREATE INDEX ix_folders_parent_id ON edms.folders (parent_id);

CREATE UNIQUE INDEX ix_folders_path ON edms.folders (path);
