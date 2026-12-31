-- AddCashMovements (pos). Generated from the EF model on 2026-12-31; reviewed by: Claude (new tables; the two new columns have a default)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE pos.shifts ADD cash_in numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE pos.shifts ADD cash_out numeric(19,4) NOT NULL DEFAULT 0.0;

CREATE TABLE pos.cash_movements (
    id uuid NOT NULL,
    shift_id uuid NOT NULL,
    client_reference character varying(100) NOT NULL,
    reason_code character varying(20) NOT NULL,
    reason_name character varying(100) NOT NULL,
    direction character varying(20) NOT NULL,
    account_code character varying(20) NOT NULL,
    amount numeric(19,4) NOT NULL,
    note character varying(200),
    void_reason character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_cash_movements PRIMARY KEY (id),
    CONSTRAINT ck_cash_movements_amount CHECK (amount > 0),
    CONSTRAINT fk_cash_movements_shifts_shift_id FOREIGN KEY (shift_id) REFERENCES pos.shifts (id) ON DELETE RESTRICT
);

CREATE TABLE pos.cash_reasons (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    direction character varying(20) NOT NULL,
    account_code character varying(20) NOT NULL,
    "limit" numeric(19,4),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_cash_reasons PRIMARY KEY (id),
    CONSTRAINT ck_cash_reasons_limit CHECK ("limit" > 0)
);

ALTER TABLE pos.shifts ADD CONSTRAINT ck_shifts_cash_moved CHECK (cash_in >= 0 AND cash_out >= 0);

CREATE UNIQUE INDEX ix_cash_movements_shift_id_client_reference ON pos.cash_movements (shift_id, client_reference);

CREATE UNIQUE INDEX ix_cash_reasons_code ON pos.cash_reasons (code);
