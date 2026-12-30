-- AddBatches (inv). Generated from the EF model on 2026-12-30; reviewed by: Claude (new tables; new columns empty or with a default, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE inv.stock_documents ADD party character varying(200);

ALTER TABLE inv.stock_documents ADD reverses_id uuid;

ALTER TABLE inv.items ADD tracks_batches boolean NOT NULL DEFAULT FALSE;

CREATE TABLE inv.stock_batches (
    id uuid NOT NULL,
    item_id uuid NOT NULL,
    code character varying(50) NOT NULL,
    expiry_date date,
    CONSTRAINT pk_stock_batches PRIMARY KEY (id),
    CONSTRAINT fk_stock_batches_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE RESTRICT
);

CREATE TABLE inv.stock_document_line_batches (
    id uuid NOT NULL,
    line_id uuid NOT NULL,
    code character varying(50) NOT NULL,
    expiry_date date,
    quantity numeric(19,4) NOT NULL,
    CONSTRAINT pk_stock_document_line_batches PRIMARY KEY (id),
    CONSTRAINT ck_stock_document_line_batches_quantity CHECK (quantity >= 0),
    CONSTRAINT fk_stock_document_line_batches_stock_document_lines_line_id FOREIGN KEY (line_id) REFERENCES inv.stock_document_lines (id) ON DELETE CASCADE
);

CREATE TABLE inv.batch_balances (
    id uuid NOT NULL,
    batch_id uuid NOT NULL,
    item_id uuid NOT NULL,
    warehouse_id uuid NOT NULL,
    quantity numeric(19,4) NOT NULL,
    CONSTRAINT pk_batch_balances PRIMARY KEY (id),
    CONSTRAINT ck_batch_balances_not_negative CHECK (quantity >= 0),
    CONSTRAINT fk_batch_balances_batches_batch_id FOREIGN KEY (batch_id) REFERENCES inv.stock_batches (id) ON DELETE RESTRICT,
    CONSTRAINT fk_batch_balances_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE RESTRICT,
    CONSTRAINT fk_batch_balances_warehouses_warehouse_id FOREIGN KEY (warehouse_id) REFERENCES inv.warehouses (id) ON DELETE RESTRICT
);

CREATE TABLE inv.batch_moves (
    id uuid NOT NULL,
    document_id uuid NOT NULL,
    batch_id uuid NOT NULL,
    item_id uuid NOT NULL,
    warehouse_id uuid NOT NULL,
    date date NOT NULL,
    quantity numeric(19,4) NOT NULL,
    CONSTRAINT pk_batch_moves PRIMARY KEY (id),
    CONSTRAINT ck_batch_moves_quantity CHECK (quantity <> 0),
    CONSTRAINT fk_batch_moves_batches_batch_id FOREIGN KEY (batch_id) REFERENCES inv.stock_batches (id) ON DELETE RESTRICT,
    CONSTRAINT fk_batch_moves_documents_document_id FOREIGN KEY (document_id) REFERENCES inv.stock_documents (id) ON DELETE RESTRICT,
    CONSTRAINT fk_batch_moves_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE RESTRICT,
    CONSTRAINT fk_batch_moves_warehouses_warehouse_id FOREIGN KEY (warehouse_id) REFERENCES inv.warehouses (id) ON DELETE RESTRICT
);

CREATE INDEX ix_stock_documents_reverses_id ON inv.stock_documents (reverses_id) WHERE reverses_id IS NOT NULL;

CREATE UNIQUE INDEX ix_batch_balances_batch_id_warehouse_id ON inv.batch_balances (batch_id, warehouse_id);

CREATE INDEX ix_batch_balances_item_id ON inv.batch_balances (item_id);

CREATE INDEX ix_batch_balances_warehouse_id_item_id ON inv.batch_balances (warehouse_id, item_id);

CREATE INDEX ix_batch_moves_batch_id_date ON inv.batch_moves (batch_id, date);

CREATE INDEX ix_batch_moves_document_id ON inv.batch_moves (document_id);

CREATE INDEX ix_batch_moves_item_id ON inv.batch_moves (item_id);

CREATE INDEX ix_batch_moves_warehouse_id ON inv.batch_moves (warehouse_id);

CREATE INDEX ix_stock_batches_expiry_date ON inv.stock_batches (expiry_date);

CREATE UNIQUE INDEX ix_stock_batches_item_id_code ON inv.stock_batches (item_id, code);

CREATE UNIQUE INDEX ix_stock_document_line_batches_line_id_code ON inv.stock_document_line_batches (line_id, code);

ALTER TABLE inv.stock_documents ADD CONSTRAINT fk_stock_documents_stock_documents_reverses_id FOREIGN KEY (reverses_id) REFERENCES inv.stock_documents (id) ON DELETE RESTRICT;
