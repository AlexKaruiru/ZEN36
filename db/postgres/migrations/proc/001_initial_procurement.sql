-- InitialProcurement (proc). Generated from the EF model on 2026-12-19; reviewed by: Claude (new proc schema, 8 tables incl. audit_log, no data)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'proc') THEN
        CREATE SCHEMA proc;
    END IF;
END $EF$;

CREATE TABLE proc.audit_log (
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

CREATE TABLE proc.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE proc.purchase_orders (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    supplier_code character varying(20) NOT NULL,
    supplier_name character varying(200) NOT NULL,
    currency_code character varying(3) NOT NULL,
    order_date date NOT NULL,
    expected_date date,
    warehouse_code character varying(30),
    reference character varying(50),
    notes character varying(500),
    state character varying(20) NOT NULL,
    net_total numeric(19,4) NOT NULL,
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
    CONSTRAINT pk_purchase_orders PRIMARY KEY (id),
    CONSTRAINT ck_purchase_orders_dates CHECK (expected_date IS NULL OR expected_date >= order_date)
);

CREATE TABLE proc.goods_receipts (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    order_id uuid NOT NULL,
    order_number character varying(20) NOT NULL,
    date date NOT NULL,
    warehouse_code character varying(30),
    notes character varying(500),
    stock_document_number character varying(20),
    posted_at timestamp with time zone,
    posting_error character varying(500),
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
    CONSTRAINT pk_goods_receipts PRIMARY KEY (id),
    CONSTRAINT fk_goods_receipts_orders_order_id FOREIGN KEY (order_id) REFERENCES proc.purchase_orders (id) ON DELETE RESTRICT
);

CREATE TABLE proc.purchase_order_lines (
    id uuid NOT NULL,
    order_id uuid NOT NULL,
    line_no integer NOT NULL,
    item_code character varying(30),
    expense_account_code character varying(20),
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    tax_code character varying(20),
    net numeric(19,4) NOT NULL,
    received numeric(19,4) NOT NULL,
    invoiced numeric(19,4) NOT NULL,
    CONSTRAINT pk_purchase_order_lines PRIMARY KEY (id),
    CONSTRAINT ck_purchase_order_lines_kind CHECK ((item_code IS NULL) <> (expense_account_code IS NULL)),
    CONSTRAINT ck_purchase_order_lines_quantities CHECK (quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND invoiced <= received),
    CONSTRAINT fk_purchase_order_lines_purchase_orders_order_id FOREIGN KEY (order_id) REFERENCES proc.purchase_orders (id) ON DELETE CASCADE
);

CREATE TABLE proc.supplier_invoices (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    order_id uuid NOT NULL,
    order_number character varying(20) NOT NULL,
    supplier_code character varying(20) NOT NULL,
    supplier_invoice_number character varying(50) NOT NULL,
    invoice_date date NOT NULL,
    bill_id uuid NOT NULL,
    bill_number character varying(20) NOT NULL,
    gross_total numeric(19,4) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_supplier_invoices PRIMARY KEY (id),
    CONSTRAINT fk_supplier_invoices_purchase_orders_order_id FOREIGN KEY (order_id) REFERENCES proc.purchase_orders (id) ON DELETE RESTRICT
);

CREATE TABLE proc.goods_receipt_lines (
    id uuid NOT NULL,
    receipt_id uuid NOT NULL,
    order_line_no integer NOT NULL,
    item_code character varying(30),
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    CONSTRAINT pk_goods_receipt_lines PRIMARY KEY (id),
    CONSTRAINT ck_goods_receipt_lines_quantity CHECK (quantity > 0),
    CONSTRAINT fk_goods_receipt_lines_goods_receipts_receipt_id FOREIGN KEY (receipt_id) REFERENCES proc.goods_receipts (id) ON DELETE CASCADE
);

CREATE TABLE proc.supplier_invoice_lines (
    id uuid NOT NULL,
    invoice_id uuid NOT NULL,
    order_line_no integer NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    CONSTRAINT pk_supplier_invoice_lines PRIMARY KEY (id),
    CONSTRAINT ck_supplier_invoice_lines_amounts CHECK (quantity > 0 AND unit_price >= 0),
    CONSTRAINT fk_supplier_invoice_lines_supplier_invoices_invoice_id FOREIGN KEY (invoice_id) REFERENCES proc.supplier_invoices (id) ON DELETE CASCADE
);

CREATE INDEX ix_audit_log_changed_at ON proc.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON proc.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_goods_receipt_lines_receipt_id_order_line_no ON proc.goods_receipt_lines (receipt_id, order_line_no);

CREATE UNIQUE INDEX ix_goods_receipts_number ON proc.goods_receipts (number);

CREATE INDEX ix_goods_receipts_order_id ON proc.goods_receipts (order_id);

CREATE UNIQUE INDEX ix_purchase_order_lines_order_id_line_no ON proc.purchase_order_lines (order_id, line_no);

CREATE UNIQUE INDEX ix_purchase_orders_number ON proc.purchase_orders (number);

CREATE INDEX ix_purchase_orders_supplier_code_order_date ON proc.purchase_orders (supplier_code, order_date);

CREATE UNIQUE INDEX ix_supplier_invoice_lines_invoice_id_order_line_no ON proc.supplier_invoice_lines (invoice_id, order_line_no);

CREATE UNIQUE INDEX ix_supplier_invoices_bill_id ON proc.supplier_invoices (bill_id);

CREATE UNIQUE INDEX ix_supplier_invoices_number ON proc.supplier_invoices (number);

CREATE INDEX ix_supplier_invoices_order_id ON proc.supplier_invoices (order_id);

CREATE UNIQUE INDEX ix_supplier_invoices_supplier_code_supplier_invoice_number ON proc.supplier_invoices (supplier_code, supplier_invoice_number);
