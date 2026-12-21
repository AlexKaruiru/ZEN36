-- InitialIdentity (iam). Generated from the EF model on 2026-12-21; reviewed by: Claude (new schema, no existing rows)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'iam') THEN
        CREATE SCHEMA iam;
    END IF;
END $EF$;

CREATE TABLE iam.audit_log (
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

CREATE TABLE iam.roles (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(100) NOT NULL,
    activated_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_roles PRIMARY KEY (id)
);

CREATE TABLE iam.security_events (
    id uuid NOT NULL,
    kind character varying(30) NOT NULL,
    user_id uuid,
    user_name character varying(100) NOT NULL,
    actor character varying(100),
    ip character varying(45),
    detail character varying(500),
    at timestamp with time zone NOT NULL,
    CONSTRAINT pk_security_events PRIMARY KEY (id)
);

CREATE TABLE iam.users (
    id uuid NOT NULL,
    user_name character varying(50) NOT NULL,
    email character varying(254) NOT NULL,
    display_name character varying(100) NOT NULL,
    is_disabled boolean NOT NULL,
    activated_at timestamp with time zone,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_users PRIMARY KEY (id),
    CONSTRAINT ck_users_lower CHECK (user_name = lower(user_name) AND email = lower(email))
);

CREATE TABLE iam.role_permissions (
    id uuid NOT NULL,
    role_id uuid NOT NULL,
    permission character varying(100) NOT NULL,
    is_proposed boolean NOT NULL,
    CONSTRAINT pk_role_permissions PRIMARY KEY (id),
    CONSTRAINT fk_role_permissions_roles_role_id FOREIGN KEY (role_id) REFERENCES iam.roles (id) ON DELETE CASCADE
);

CREATE TABLE iam.password_history (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    password_hash character varying(200) NOT NULL,
    changed_at timestamp with time zone NOT NULL,
    CONSTRAINT pk_password_history PRIMARY KEY (id),
    CONSTRAINT fk_password_history_users_user_id FOREIGN KEY (user_id) REFERENCES iam.users (id) ON DELETE RESTRICT
);

CREATE TABLE iam.refresh_tokens (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    family_id uuid NOT NULL,
    token_hash character(64) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    revoked_at timestamp with time zone,
    revoke_reason character varying(50),
    created_by_ip character varying(45),
    CONSTRAINT pk_refresh_tokens PRIMARY KEY (id),
    CONSTRAINT ck_refresh_tokens_expiry CHECK (expires_at > created_at),
    CONSTRAINT fk_refresh_tokens_users_user_id FOREIGN KEY (user_id) REFERENCES iam.users (id) ON DELETE RESTRICT
);

CREATE TABLE iam.user_credentials (
    id uuid NOT NULL,
    password_hash character varying(200) NOT NULL,
    password_changed_at timestamp with time zone NOT NULL,
    must_change_password boolean NOT NULL,
    failed_attempts integer NOT NULL,
    locked_at timestamp with time zone,
    lock_reason character varying(200),
    last_login_at timestamp with time zone,
    CONSTRAINT pk_user_credentials PRIMARY KEY (id),
    CONSTRAINT ck_user_credentials_attempts CHECK (failed_attempts >= 0),
    CONSTRAINT fk_user_credentials_users_id FOREIGN KEY (id) REFERENCES iam.users (id) ON DELETE RESTRICT
);

CREATE TABLE iam.user_roles (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    role_id uuid NOT NULL,
    is_proposed boolean NOT NULL,
    CONSTRAINT pk_user_roles PRIMARY KEY (id),
    CONSTRAINT fk_user_roles_roles_role_id FOREIGN KEY (role_id) REFERENCES iam.roles (id) ON DELETE RESTRICT,
    CONSTRAINT fk_user_roles_users_user_id FOREIGN KEY (user_id) REFERENCES iam.users (id) ON DELETE CASCADE
);

CREATE INDEX ix_audit_log_changed_at ON iam.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON iam.audit_log (entity_type, entity_id);

CREATE INDEX ix_password_history_user_id_changed_at ON iam.password_history (user_id, changed_at);

CREATE UNIQUE INDEX ix_refresh_tokens_token_hash ON iam.refresh_tokens (token_hash);

CREATE INDEX ix_refresh_tokens_user_id_family_id ON iam.refresh_tokens (user_id, family_id);

CREATE UNIQUE INDEX ix_role_permissions_role_id_permission_is_proposed ON iam.role_permissions (role_id, permission, is_proposed);

CREATE UNIQUE INDEX ix_roles_code ON iam.roles (code);

CREATE INDEX ix_security_events_at ON iam.security_events (at);

CREATE INDEX ix_security_events_user_id_at ON iam.security_events (user_id, at);

CREATE INDEX ix_user_roles_role_id ON iam.user_roles (role_id);

CREATE UNIQUE INDEX ix_user_roles_user_id_role_id_is_proposed ON iam.user_roles (user_id, role_id, is_proposed);

CREATE UNIQUE INDEX ix_users_email ON iam.users (email);

CREATE UNIQUE INDEX ix_users_user_name ON iam.users (user_name);
