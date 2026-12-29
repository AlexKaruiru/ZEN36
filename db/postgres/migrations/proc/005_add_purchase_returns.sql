-- AddPurchaseReturns (proc). Generated from the EF model on 2026-12-28; reviewed by: Claude (new tables; nothing returned so far, so 0)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE proc.purchase_order_lines DROP CONSTRAINT ck_purchase_order_lines_quantities;

ALTER TABLE proc.purchase_order_lines ADD returned numeric(19,4) NOT NULL DEFAULT 0.0;

CREATE TABLE proc.purchase_returns (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    order_id uuid NOT NULL,
    order_number character varying(20) NOT NULL,
    supplier_code character varying(20) NOT NULL,
    receipt_id uuid NOT NULL,
    receipt_number character varying(20) NOT NULL,
    invoice_id uuid,
    invoice_number character varying(20),
    date date NOT NULL,
    reason character varying(200) NOT NULL,
    debit_note_id uuid,
    debit_note_number character varying(20),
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
    CONSTRAINT pk_purchase_returns PRIMARY KEY (id),
    CONSTRAINT fk_purchase_returns_goods_receipts_receipt_id FOREIGN KEY (receipt_id) REFERENCES proc.goods_receipts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_purchase_returns_invoices_invoice_id FOREIGN KEY (invoice_id) REFERENCES proc.supplier_invoices (id) ON DELETE RESTRICT,
    CONSTRAINT fk_purchase_returns_purchase_orders_order_id FOREIGN KEY (order_id) REFERENCES proc.purchase_orders (id) ON DELETE RESTRICT
);

CREATE TABLE proc.purchase_return_lines (
    id uuid NOT NULL,
    return_id uuid NOT NULL,
    order_line_no integer NOT NULL,
    item_code character varying(30),
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,6) NOT NULL,
    CONSTRAINT pk_purchase_return_lines PRIMARY KEY (id),
    CONSTRAINT ck_purchase_return_lines_quantity CHECK (quantity > 0),
    CONSTRAINT fk_purchase_return_lines_purchase_returns_return_id FOREIGN KEY (return_id) REFERENCES proc.purchase_returns (id) ON DELETE CASCADE
);

ALTER TABLE proc.purchase_order_lines ADD CONSTRAINT ck_purchase_order_lines_quantities CHECK (quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= received);

CREATE UNIQUE INDEX ix_purchase_return_lines_return_id_order_line_no ON proc.purchase_return_lines (return_id, order_line_no);

CREATE INDEX ix_purchase_returns_invoice_id ON proc.purchase_returns (invoice_id);

CREATE UNIQUE INDEX ix_purchase_returns_number ON proc.purchase_returns (number);

CREATE INDEX ix_purchase_returns_order_id ON proc.purchase_returns (order_id);

CREATE INDEX ix_purchase_returns_receipt_id ON proc.purchase_returns (receipt_id);
