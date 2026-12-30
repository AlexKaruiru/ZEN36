-- AddLandedCost (proc). Generated from the EF model on 2026-12-30; reviewed by: Claude (new tables)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE proc.landed_costs (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    date date NOT NULL,
    reference character varying(50),
    notes character varying(500),
    warehouse_code character varying(30) NOT NULL,
    total numeric(19,4) NOT NULL,
    in_stock numeric(19,4),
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
    CONSTRAINT pk_landed_costs PRIMARY KEY (id),
    CONSTRAINT ck_landed_costs_amounts CHECK (total > 0 AND (posted_at IS NULL OR (in_stock >= 0 AND in_stock <= total)))
);

CREATE TABLE proc.landed_cost_items (
    id uuid NOT NULL,
    landed_cost_id uuid NOT NULL,
    item_code character varying(30) NOT NULL,
    description character varying(200) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    value numeric(19,4) NOT NULL,
    unit_weight numeric(19,6),
    share numeric(19,4) NOT NULL,
    CONSTRAINT pk_landed_cost_items PRIMARY KEY (id),
    CONSTRAINT ck_landed_cost_items_amounts CHECK (quantity > 0 AND value >= 0 AND share >= 0),
    CONSTRAINT fk_landed_cost_items_landed_costs_landed_cost_id FOREIGN KEY (landed_cost_id) REFERENCES proc.landed_costs (id) ON DELETE CASCADE
);

CREATE TABLE proc.landed_cost_lines (
    id uuid NOT NULL,
    landed_cost_id uuid NOT NULL,
    line_no integer NOT NULL,
    description character varying(200) NOT NULL,
    amount numeric(19,4) NOT NULL,
    basis character varying(20) NOT NULL,
    item_code character varying(30),
    CONSTRAINT pk_landed_cost_lines PRIMARY KEY (id),
    CONSTRAINT ck_landed_cost_lines_amount CHECK (amount > 0),
    CONSTRAINT fk_landed_cost_lines_landed_costs_landed_cost_id FOREIGN KEY (landed_cost_id) REFERENCES proc.landed_costs (id) ON DELETE CASCADE
);

CREATE TABLE proc.landed_cost_receipts (
    id uuid NOT NULL,
    landed_cost_id uuid NOT NULL,
    receipt_id uuid NOT NULL,
    receipt_number character varying(20) NOT NULL,
    order_number character varying(20) NOT NULL,
    CONSTRAINT pk_landed_cost_receipts PRIMARY KEY (id),
    CONSTRAINT fk_landed_cost_receipts_goods_receipts_receipt_id FOREIGN KEY (receipt_id) REFERENCES proc.goods_receipts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_landed_cost_receipts_landed_costs_landed_cost_id FOREIGN KEY (landed_cost_id) REFERENCES proc.landed_costs (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX ix_landed_cost_items_landed_cost_id_item_code ON proc.landed_cost_items (landed_cost_id, item_code);

CREATE UNIQUE INDEX ix_landed_cost_lines_landed_cost_id_line_no ON proc.landed_cost_lines (landed_cost_id, line_no);

CREATE UNIQUE INDEX ix_landed_cost_receipts_landed_cost_id_receipt_id ON proc.landed_cost_receipts (landed_cost_id, receipt_id);

CREATE INDEX ix_landed_cost_receipts_receipt_id ON proc.landed_cost_receipts (receipt_id);

CREATE UNIQUE INDEX ix_landed_costs_number ON proc.landed_costs (number);
