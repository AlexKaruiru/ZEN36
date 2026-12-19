-- InitialSales (sales). Generated from the EF model on 2026-12-19; reviewed by: Claude (new sales schema, 8 tables incl. audit_log, no data)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'sales') THEN
        CREATE SCHEMA sales;
    END IF;
END $EF$;

CREATE TABLE sales.audit_log (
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

CREATE TABLE sales.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE sales.sales_orders (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    customer_code character varying(20) NOT NULL,
    customer_name character varying(200) NOT NULL,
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
    CONSTRAINT pk_sales_orders PRIMARY KEY (id),
    CONSTRAINT ck_sales_orders_dates CHECK (expected_date IS NULL OR expected_date >= order_date)
);

CREATE TABLE sales.deliveries (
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
    CONSTRAINT pk_deliveries PRIMARY KEY (id),
    CONSTRAINT fk_deliveries_orders_order_id FOREIGN KEY (order_id) REFERENCES sales.sales_orders (id) ON DELETE RESTRICT
);

CREATE TABLE sales.sales_invoices (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    order_id uuid NOT NULL,
    order_number character varying(20) NOT NULL,
    customer_code character varying(20) NOT NULL,
    invoice_date date NOT NULL,
    ar_invoice_id uuid NOT NULL,
    ar_invoice_number character varying(20) NOT NULL,
    gross_total numeric(19,4) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_sales_invoices PRIMARY KEY (id),
    CONSTRAINT fk_sales_invoices_orders_order_id FOREIGN KEY (order_id) REFERENCES sales.sales_orders (id) ON DELETE RESTRICT
);

CREATE TABLE sales.sales_order_lines (
    id uuid NOT NULL,
    order_id uuid NOT NULL,
    line_no integer NOT NULL,
    item_code character varying(30),
    income_account_code character varying(20) NOT NULL,
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    tax_code character varying(20),
    net numeric(19,4) NOT NULL,
    delivered numeric(19,4) NOT NULL,
    invoiced numeric(19,4) NOT NULL,
    CONSTRAINT pk_sales_order_lines PRIMARY KEY (id),
    CONSTRAINT ck_sales_order_lines_quantities CHECK (quantity > 0 AND unit_price >= 0 AND delivered >= 0 AND delivered <= quantity AND invoiced >= 0 AND invoiced <= delivered),
    CONSTRAINT fk_sales_order_lines_sales_orders_order_id FOREIGN KEY (order_id) REFERENCES sales.sales_orders (id) ON DELETE CASCADE
);

CREATE TABLE sales.delivery_lines (
    id uuid NOT NULL,
    delivery_id uuid NOT NULL,
    order_line_no integer NOT NULL,
    item_code character varying(30),
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    CONSTRAINT pk_delivery_lines PRIMARY KEY (id),
    CONSTRAINT ck_delivery_lines_quantity CHECK (quantity > 0),
    CONSTRAINT fk_delivery_lines_deliveries_delivery_id FOREIGN KEY (delivery_id) REFERENCES sales.deliveries (id) ON DELETE CASCADE
);

CREATE TABLE sales.sales_invoice_lines (
    id uuid NOT NULL,
    invoice_id uuid NOT NULL,
    order_line_no integer NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    CONSTRAINT pk_sales_invoice_lines PRIMARY KEY (id),
    CONSTRAINT ck_sales_invoice_lines_amounts CHECK (quantity > 0 AND unit_price >= 0),
    CONSTRAINT fk_sales_invoice_lines_sales_invoices_invoice_id FOREIGN KEY (invoice_id) REFERENCES sales.sales_invoices (id) ON DELETE CASCADE
);

CREATE INDEX ix_audit_log_changed_at ON sales.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON sales.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_deliveries_number ON sales.deliveries (number);

CREATE INDEX ix_deliveries_order_id ON sales.deliveries (order_id);

CREATE UNIQUE INDEX ix_delivery_lines_delivery_id_order_line_no ON sales.delivery_lines (delivery_id, order_line_no);

CREATE UNIQUE INDEX ix_sales_invoice_lines_invoice_id_order_line_no ON sales.sales_invoice_lines (invoice_id, order_line_no);

CREATE UNIQUE INDEX ix_sales_invoices_ar_invoice_id ON sales.sales_invoices (ar_invoice_id);

CREATE INDEX ix_sales_invoices_customer_code_invoice_date ON sales.sales_invoices (customer_code, invoice_date);

CREATE UNIQUE INDEX ix_sales_invoices_number ON sales.sales_invoices (number);

CREATE INDEX ix_sales_invoices_order_id ON sales.sales_invoices (order_id);

CREATE UNIQUE INDEX ix_sales_order_lines_order_id_line_no ON sales.sales_order_lines (order_id, line_no);

CREATE INDEX ix_sales_orders_customer_code_order_date ON sales.sales_orders (customer_code, order_date);

CREATE UNIQUE INDEX ix_sales_orders_number ON sales.sales_orders (number);
