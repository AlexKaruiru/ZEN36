-- AddSalesReturns (sales). Generated from the EF model on 2026-12-28; reviewed by: Claude (new tables; nothing returned so far, so 0)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE sales.sales_order_lines DROP CONSTRAINT ck_sales_order_lines_quantities;

ALTER TABLE sales.sales_order_lines ADD returned numeric(19,4) NOT NULL DEFAULT 0.0;

CREATE TABLE sales.sales_returns (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    order_id uuid NOT NULL,
    order_number character varying(20) NOT NULL,
    customer_code character varying(20) NOT NULL,
    delivery_id uuid NOT NULL,
    delivery_number character varying(20) NOT NULL,
    invoice_id uuid,
    invoice_number character varying(20),
    date date NOT NULL,
    reason character varying(200) NOT NULL,
    credit_note_id uuid,
    credit_note_number character varying(20),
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
    maker character varying(100),
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_sales_returns PRIMARY KEY (id),
    CONSTRAINT fk_sales_returns_deliveries_delivery_id FOREIGN KEY (delivery_id) REFERENCES sales.deliveries (id) ON DELETE RESTRICT,
    CONSTRAINT fk_sales_returns_sales_invoices_invoice_id FOREIGN KEY (invoice_id) REFERENCES sales.sales_invoices (id) ON DELETE RESTRICT,
    CONSTRAINT fk_sales_returns_sales_orders_order_id FOREIGN KEY (order_id) REFERENCES sales.sales_orders (id) ON DELETE RESTRICT
);

CREATE TABLE sales.sales_return_lines (
    id uuid NOT NULL,
    return_id uuid NOT NULL,
    order_line_no integer NOT NULL,
    item_code character varying(30),
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    to_stock boolean NOT NULL,
    CONSTRAINT pk_sales_return_lines PRIMARY KEY (id),
    CONSTRAINT ck_sales_return_lines_quantity CHECK (quantity > 0),
    CONSTRAINT fk_sales_return_lines_sales_returns_return_id FOREIGN KEY (return_id) REFERENCES sales.sales_returns (id) ON DELETE CASCADE
);

ALTER TABLE sales.sales_order_lines ADD CONSTRAINT ck_sales_order_lines_quantities CHECK (quantity > 0 AND unit_price >= 0 AND delivered >= 0 AND delivered <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= delivered);

CREATE UNIQUE INDEX ix_sales_return_lines_return_id_order_line_no ON sales.sales_return_lines (return_id, order_line_no);

CREATE INDEX ix_sales_returns_delivery_id ON sales.sales_returns (delivery_id);

CREATE INDEX ix_sales_returns_invoice_id ON sales.sales_returns (invoice_id);

CREATE UNIQUE INDEX ix_sales_returns_number ON sales.sales_returns (number);

CREATE INDEX ix_sales_returns_order_id ON sales.sales_returns (order_id);
