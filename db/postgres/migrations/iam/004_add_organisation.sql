-- AddOrganisation (iam). Generated from the EF model on 2026-12-21; reviewed by: Claude (new tables only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE iam.org_units (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    kind character varying(20) NOT NULL,
    parent_id uuid,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_org_units PRIMARY KEY (id),
    CONSTRAINT ck_org_units_code_upper CHECK (code = upper(code)),
    CONSTRAINT fk_org_units_org_units_parent_id FOREIGN KEY (parent_id) REFERENCES iam.org_units (id) ON DELETE RESTRICT
);

CREATE TABLE iam.user_org_scopes (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    org_unit_id uuid NOT NULL,
    CONSTRAINT pk_user_org_scopes PRIMARY KEY (id),
    CONSTRAINT fk_user_org_scopes_org_units_org_unit_id FOREIGN KEY (org_unit_id) REFERENCES iam.org_units (id) ON DELETE RESTRICT,
    CONSTRAINT fk_user_org_scopes_users_user_id FOREIGN KEY (user_id) REFERENCES iam.users (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_org_units_code ON iam.org_units (code);

CREATE UNIQUE INDEX ix_org_units_kind ON iam.org_units (kind) WHERE kind = 'Company';

CREATE INDEX ix_org_units_parent_id ON iam.org_units (parent_id);

CREATE INDEX ix_user_org_scopes_org_unit_id ON iam.user_org_scopes (org_unit_id);

CREATE UNIQUE INDEX ix_user_org_scopes_user_id_org_unit_id ON iam.user_org_scopes (user_id, org_unit_id);
