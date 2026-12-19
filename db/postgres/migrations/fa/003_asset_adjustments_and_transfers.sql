-- AssetAdjustmentsAndTransfers (fa). Generated from the EF model on 2026-12-19; reviewed by: Claude (2 new tables, 2 asset columns with default; no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE fa.assets ADD rebase_accumulated numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE fa.assets ADD rebase_month date;

CREATE TABLE fa.adjustments (
    id uuid NOT NULL,
    asset_id uuid NOT NULL,
    asset_number character varying(20) NOT NULL,
    kind character varying(20) NOT NULL,
    date date NOT NULL,
    amount numeric(19,4) NOT NULL,
    contra_account_code character varying(20) NOT NULL,
    reason character varying(200) NOT NULL,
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
    CONSTRAINT pk_adjustments PRIMARY KEY (id),
    CONSTRAINT ck_adjustments_amount CHECK (amount > 0),
    CONSTRAINT fk_adjustments_assets_asset_id FOREIGN KEY (asset_id) REFERENCES fa.assets (id) ON DELETE RESTRICT
);

CREATE TABLE fa.transfers (
    id uuid NOT NULL,
    asset_id uuid NOT NULL,
    from_location character varying(100),
    to_location character varying(100),
    date date NOT NULL,
    reason character varying(200),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_transfers PRIMARY KEY (id),
    CONSTRAINT fk_transfers_assets_asset_id FOREIGN KEY (asset_id) REFERENCES fa.assets (id) ON DELETE RESTRICT
);

CREATE INDEX ix_adjustments_asset_id ON fa.adjustments (asset_id);

CREATE UNIQUE INDEX ix_adjustments_number ON fa.adjustments (number);

CREATE INDEX ix_transfers_asset_id_date ON fa.transfers (asset_id, date);
