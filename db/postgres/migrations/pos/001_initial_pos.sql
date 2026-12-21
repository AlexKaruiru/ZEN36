-- InitialPos (pos). Generated from the EF model on 2026-12-21; reviewed by: Claude (new schema, no existing rows)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'pos') THEN
        CREATE SCHEMA pos;
    END IF;
END $EF$;

CREATE TABLE pos.audit_log (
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

CREATE TABLE pos.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE pos.payment_methods (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    kind character varying(20) NOT NULL,
    account_code character varying(20),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_payment_methods PRIMARY KEY (id),
    CONSTRAINT ck_payment_methods_account CHECK ((kind = 'Cash') = (account_code IS NULL))
);

CREATE TABLE pos.tills (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(100) NOT NULL,
    warehouse_code character varying(20) NOT NULL,
    cash_account_code character varying(20) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_tills PRIMARY KEY (id)
);

CREATE TABLE pos.shifts (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    till_id uuid NOT NULL,
    till_code character varying(20) NOT NULL,
    cashier character varying(100) NOT NULL,
    opened_at timestamp with time zone NOT NULL,
    opening_float numeric(19,4) NOT NULL,
    status character varying(20) NOT NULL,
    closed_at timestamp with time zone,
    expected_cash numeric(19,4),
    counted_cash numeric(19,4),
    variance numeric(19,4),
    close_note character varying(500),
    journal_number bigint,
    stock_issue_number character varying(30),
    posted boolean NOT NULL,
    posting_error character varying(2000),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_shifts PRIMARY KEY (id),
    CONSTRAINT ck_shifts_closed CHECK ((status = 'Closed') = (closed_at IS NOT NULL AND counted_cash IS NOT NULL AND expected_cash IS NOT NULL AND variance IS NOT NULL)),
    CONSTRAINT ck_shifts_float CHECK (opening_float >= 0),
    CONSTRAINT fk_shifts_tills_till_id FOREIGN KEY (till_id) REFERENCES pos.tills (id) ON DELETE RESTRICT
);

CREATE TABLE pos.sales (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    shift_id uuid NOT NULL,
    client_reference character varying(100) NOT NULL,
    sold_at timestamp with time zone NOT NULL,
    customer_name character varying(100),
    total numeric(19,4) NOT NULL,
    change numeric(19,4) NOT NULL,
    status character varying(20) NOT NULL,
    void_reason character varying(500),
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_sales PRIMARY KEY (id),
    CONSTRAINT ck_sales_amounts CHECK (total >= 0 AND change >= 0),
    CONSTRAINT fk_sales_shifts_shift_id FOREIGN KEY (shift_id) REFERENCES pos.shifts (id) ON DELETE RESTRICT
);

CREATE TABLE pos.sale_lines (
    id uuid NOT NULL,
    sale_id uuid NOT NULL,
    line_no integer NOT NULL,
    item_code character varying(20) NOT NULL,
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,4) NOT NULL,
    gross numeric(19,4) NOT NULL,
    net numeric(19,4) NOT NULL,
    tax numeric(19,4) NOT NULL,
    tax_code character varying(20),
    output_tax_account_code character varying(20),
    CONSTRAINT pk_sale_lines PRIMARY KEY (id),
    CONSTRAINT ck_sale_lines_amounts CHECK (quantity > 0 AND unit_price >= 0 AND net + tax = gross),
    CONSTRAINT fk_sale_lines_sales_sale_id FOREIGN KEY (sale_id) REFERENCES pos.sales (id) ON DELETE RESTRICT
);

CREATE TABLE pos.sale_payments (
    id uuid NOT NULL,
    sale_id uuid NOT NULL,
    method_code character varying(20) NOT NULL,
    kind character varying(20) NOT NULL,
    account_code character varying(20),
    amount numeric(19,4) NOT NULL,
    reference character varying(100),
    CONSTRAINT pk_sale_payments PRIMARY KEY (id),
    CONSTRAINT ck_sale_payments_amount CHECK (amount > 0),
    CONSTRAINT fk_sale_payments_sales_sale_id FOREIGN KEY (sale_id) REFERENCES pos.sales (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON pos.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON pos.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_payment_methods_code ON pos.payment_methods (code);

CREATE UNIQUE INDEX ix_sale_lines_sale_id_line_no ON pos.sale_lines (sale_id, line_no);

CREATE INDEX ix_sale_payments_sale_id ON pos.sale_payments (sale_id);

CREATE UNIQUE INDEX ix_sales_client_reference ON pos.sales (client_reference);

CREATE UNIQUE INDEX ix_sales_number ON pos.sales (number);

CREATE INDEX ix_sales_shift_id ON pos.sales (shift_id);

CREATE UNIQUE INDEX ix_shifts_number ON pos.shifts (number);

CREATE INDEX ix_shifts_status_posted ON pos.shifts (status, posted);

CREATE UNIQUE INDEX ix_shifts_till_id ON pos.shifts (till_id) WHERE status = 'Open';

CREATE UNIQUE INDEX ix_tills_code ON pos.tills (code);
