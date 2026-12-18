-- AddTaxCodes (ledger). Generated from the EF model on 2026-12-18; reviewed by: Claude (new table only, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.tax_codes (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    rate numeric(7,4) NOT NULL,
    output_account_code character varying(20),
    input_account_code character varying(20),
    is_active boolean NOT NULL,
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
    CONSTRAINT pk_tax_codes PRIMARY KEY (id),
    CONSTRAINT ck_tax_codes_rate CHECK (rate >= 0 AND rate <= 100)
);

CREATE UNIQUE INDEX ix_tax_codes_code ON ledger.tax_codes (code);
