-- AddSettingChanges (iam). Generated from the EF model on 2026-12-25; reviewed by: Claude (new table only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE iam.setting_changes (
    id uuid NOT NULL,
    key character varying(150) NOT NULL,
    old_value character varying(200),
    new_value character varying(200),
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
    CONSTRAINT pk_setting_changes PRIMARY KEY (id)
);

CREATE INDEX ix_setting_changes_key_verified_at ON iam.setting_changes (key, verified_at);

CREATE UNIQUE INDEX ux_setting_changes_waiting ON iam.setting_changes (key) WHERE status = 'Pending' AND NOT is_deleted;
