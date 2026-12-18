-- AddCurrencies (ledger). Generated from the EF model on 2026-12-18; reviewed by: Claude (2 new tables, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.currencies (
    id uuid NOT NULL,
    code character varying(3) NOT NULL,
    name character varying(100) NOT NULL,
    decimal_places integer NOT NULL,
    is_base boolean NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_currencies PRIMARY KEY (id),
    CONSTRAINT ak_currencies_code UNIQUE (code),
    CONSTRAINT ck_currencies_code CHECK (code ~ '^[A-Z]{3}$'),
    CONSTRAINT ck_currencies_decimals CHECK (decimal_places BETWEEN 0 AND 4)
);

CREATE TABLE ledger.exchange_rates (
    id uuid NOT NULL,
    currency_code character varying(3) NOT NULL,
    rate_date date NOT NULL,
    rate numeric(18,8) NOT NULL,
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
    CONSTRAINT pk_exchange_rates PRIMARY KEY (id),
    CONSTRAINT ck_exchange_rates_rate CHECK (rate > 0),
    CONSTRAINT fk_exchange_rates_currencies_currency_code FOREIGN KEY (currency_code) REFERENCES ledger.currencies (code) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ux_currencies_one_base ON ledger.currencies (is_base) WHERE is_base;

CREATE UNIQUE INDEX ix_exchange_rates_currency_code_rate_date ON ledger.exchange_rates (currency_code, rate_date);
