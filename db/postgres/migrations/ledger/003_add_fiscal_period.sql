-- AddFiscalPeriod (ledger). Generated from the EF model on 2026-12-16; reviewed by: Claude (new table only, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.fiscal_periods (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    start_date date NOT NULL,
    end_date date NOT NULL,
    status character varying(20) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_fiscal_periods PRIMARY KEY (id),
    CONSTRAINT ck_fiscal_periods_dates CHECK (end_date >= start_date)
);

CREATE UNIQUE INDEX ix_fiscal_periods_code ON ledger.fiscal_periods (code);

CREATE INDEX ix_fiscal_periods_start_date ON ledger.fiscal_periods (start_date);
