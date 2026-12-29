-- AddConnectedApps (iam). Generated from the EF model on 2026-12-29; reviewed by: Claude (new tables only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE iam.connected_apps (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(100) NOT NULL,
    contact character varying(200),
    role_id uuid NOT NULL,
    requests_per_minute integer NOT NULL,
    allowed_addresses character varying(1000),
    is_disabled boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    maker character varying(100),
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_connected_apps PRIMARY KEY (id),
    CONSTRAINT fk_connected_apps_roles_role_id FOREIGN KEY (role_id) REFERENCES iam.roles (id) ON DELETE RESTRICT
);

CREATE TABLE iam.app_keys (
    id uuid NOT NULL,
    app_id uuid NOT NULL,
    prefix character varying(20) NOT NULL,
    key_hash character varying(64) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    revoked_by character varying(100),
    revoked_at timestamp with time zone,
    last_used_at timestamp with time zone,
    last_address character varying(45),
    CONSTRAINT pk_app_keys PRIMARY KEY (id),
    CONSTRAINT fk_app_keys_connected_apps_app_id FOREIGN KEY (app_id) REFERENCES iam.connected_apps (id) ON DELETE RESTRICT
);

CREATE INDEX ix_app_keys_app_id ON iam.app_keys (app_id);

CREATE UNIQUE INDEX ix_app_keys_prefix ON iam.app_keys (prefix);

CREATE UNIQUE INDEX ix_connected_apps_code ON iam.connected_apps (code);

CREATE INDEX ix_connected_apps_role_id ON iam.connected_apps (role_id);
