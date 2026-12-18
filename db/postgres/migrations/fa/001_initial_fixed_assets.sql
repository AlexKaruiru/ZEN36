-- InitialFixedAssets (fa). Generated from the EF model on 2026-12-18; reviewed by: Claude (new fa schema, 7 tables, no data)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'fa') THEN
        CREATE SCHEMA fa;
    END IF;
END $EF$;

CREATE TABLE fa.asset_categories (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    method character varying(20) NOT NULL,
    useful_life_months integer,
    annual_rate_percent numeric(7,4),
    asset_account_code character varying(20) NOT NULL,
    accumulated_depreciation_account_code character varying(20) NOT NULL,
    depreciation_expense_account_code character varying(20) NOT NULL,
    disposal_account_code character varying(20) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_asset_categories PRIMARY KEY (id),
    CONSTRAINT ck_asset_categories_terms CHECK ((method = 'StraightLine' AND useful_life_months BETWEEN 1 AND 1200 AND annual_rate_percent IS NULL) OR (method = 'ReducingBalance' AND annual_rate_percent > 0 AND annual_rate_percent <= 100 AND useful_life_months IS NULL))
);

CREATE TABLE fa.audit_log (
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

CREATE TABLE fa.depreciation_runs (
    id uuid NOT NULL,
    month date NOT NULL,
    total numeric(19,4) NOT NULL,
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
    number character varying(20) NOT NULL,
    journal_id uuid,
    posting_error character varying(500),
    CONSTRAINT pk_depreciation_runs PRIMARY KEY (id),
    CONSTRAINT ck_depreciation_runs_month CHECK (EXTRACT(DAY FROM month) = 1 AND total > 0)
);

CREATE TABLE fa.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE fa.assets (
    id uuid NOT NULL,
    name character varying(200) NOT NULL,
    description character varying(500),
    location character varying(100),
    serial_number character varying(100),
    category_id uuid NOT NULL,
    category_code character varying(20) NOT NULL,
    acquisition_date date NOT NULL,
    cost numeric(19,4) NOT NULL,
    residual_value numeric(19,4) NOT NULL,
    funding_account_code character varying(20) NOT NULL,
    method character varying(20) NOT NULL,
    useful_life_months integer,
    annual_rate_percent numeric(7,4),
    asset_account_code character varying(20) NOT NULL,
    accumulated_depreciation_account_code character varying(20) NOT NULL,
    depreciation_expense_account_code character varying(20) NOT NULL,
    disposal_account_code character varying(20) NOT NULL,
    depreciation_start_month date NOT NULL,
    opening_accumulated_depreciation numeric(19,4) NOT NULL,
    accumulated_depreciation numeric(19,4) NOT NULL,
    depreciated_to_month date,
    disposed_on date,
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
    number character varying(20) NOT NULL,
    journal_id uuid,
    posting_error character varying(500),
    CONSTRAINT pk_assets PRIMARY KEY (id),
    CONSTRAINT ck_assets_amounts CHECK (cost > 0 AND residual_value >= 0 AND residual_value < cost AND accumulated_depreciation >= 0 AND accumulated_depreciation <= cost - residual_value),
    CONSTRAINT ck_assets_start CHECK (EXTRACT(DAY FROM depreciation_start_month) = 1),
    CONSTRAINT fk_assets_asset_categories_category_id FOREIGN KEY (category_id) REFERENCES fa.asset_categories (id) ON DELETE RESTRICT
);

CREATE TABLE fa.depreciation_run_lines (
    id uuid NOT NULL,
    run_id uuid NOT NULL,
    asset_id uuid NOT NULL,
    asset_number character varying(20) NOT NULL,
    expense_account_code character varying(20) NOT NULL,
    accumulated_account_code character varying(20) NOT NULL,
    amount numeric(19,4) NOT NULL,
    CONSTRAINT pk_depreciation_run_lines PRIMARY KEY (id),
    CONSTRAINT ck_depreciation_run_lines_amount CHECK (amount > 0),
    CONSTRAINT fk_depreciation_run_lines_assets_asset_id FOREIGN KEY (asset_id) REFERENCES fa.assets (id) ON DELETE RESTRICT,
    CONSTRAINT fk_depreciation_run_lines_depreciation_runs_run_id FOREIGN KEY (run_id) REFERENCES fa.depreciation_runs (id) ON DELETE CASCADE
);

CREATE TABLE fa.disposals (
    id uuid NOT NULL,
    asset_id uuid NOT NULL,
    asset_number character varying(20) NOT NULL,
    disposal_date date NOT NULL,
    proceeds numeric(19,4) NOT NULL,
    proceeds_account_code character varying(20),
    reason character varying(200) NOT NULL,
    gain_or_loss numeric(19,4),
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
    number character varying(20) NOT NULL,
    journal_id uuid,
    posting_error character varying(500),
    CONSTRAINT pk_disposals PRIMARY KEY (id),
    CONSTRAINT ck_disposals_proceeds CHECK (proceeds >= 0 AND (proceeds = 0 OR proceeds_account_code IS NOT NULL)),
    CONSTRAINT fk_disposals_assets_asset_id FOREIGN KEY (asset_id) REFERENCES fa.assets (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ix_asset_categories_code ON fa.asset_categories (code);

CREATE INDEX ix_assets_category_id ON fa.assets (category_id);

CREATE UNIQUE INDEX ix_assets_number ON fa.assets (number);

CREATE INDEX ix_audit_log_changed_at ON fa.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON fa.audit_log (entity_type, entity_id);

CREATE INDEX ix_depreciation_run_lines_asset_id ON fa.depreciation_run_lines (asset_id);

CREATE UNIQUE INDEX ix_depreciation_run_lines_run_id_asset_id ON fa.depreciation_run_lines (run_id, asset_id);

CREATE UNIQUE INDEX ix_depreciation_runs_month ON fa.depreciation_runs (month) WHERE status <> 'Rejected';

CREATE UNIQUE INDEX ix_disposals_asset_id ON fa.disposals (asset_id) WHERE status <> 'Rejected';

CREATE UNIQUE INDEX ix_disposals_number ON fa.disposals (number);
