-- AddImportHooks (iam). Generated from the EF model on 2026-12-30; reviewed by: Claude (two new tables)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE iam.import_hooks (
    id uuid NOT NULL,
    app_id uuid NOT NULL,
    name character varying(100) NOT NULL,
    target character varying(30) NOT NULL,
    rows_at character varying(200),
    fields jsonb NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_import_hooks PRIMARY KEY (id),
    CONSTRAINT fk_import_hooks_connected_apps_app_id FOREIGN KEY (app_id) REFERENCES iam.connected_apps (id) ON DELETE RESTRICT
);

CREATE TABLE iam.import_deliveries (
    id uuid NOT NULL,
    hook_id uuid NOT NULL,
    delivery_key character varying(100) NOT NULL,
    received_at timestamp with time zone NOT NULL,
    status character varying(20) NOT NULL,
    rows integer NOT NULL,
    body text,
    problems jsonb NOT NULL,
    tries integer NOT NULL,
    tried_at timestamp with time zone NOT NULL,
    handled_by character varying(100),
    handled_at timestamp with time zone,
    CONSTRAINT pk_import_deliveries PRIMARY KEY (id),
    CONSTRAINT fk_import_deliveries_import_hooks_hook_id FOREIGN KEY (hook_id) REFERENCES iam.import_hooks (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_import_deliveries_hook_id_delivery_key ON iam.import_deliveries (hook_id, delivery_key);

CREATE INDEX ix_import_deliveries_hook_id_received_at ON iam.import_deliveries (hook_id, received_at);

CREATE INDEX ix_import_hooks_app_id ON iam.import_hooks (app_id);
