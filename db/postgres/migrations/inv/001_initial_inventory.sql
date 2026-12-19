-- InitialInventory (inv). Generated from the EF model on 2026-12-19; reviewed by: Claude (new inv schema, 8 tables incl. audit_log, no data)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM pg_namespace WHERE nspname = 'inv') THEN
        CREATE SCHEMA inv;
    END IF;
END $EF$;

CREATE TABLE inv.audit_log (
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

CREATE TABLE inv.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE inv.items (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(200) NOT NULL,
    unit character varying(20) NOT NULL,
    inventory_account_code character varying(20) NOT NULL,
    adjustment_account_code character varying(20) NOT NULL,
    reorder_level numeric(19,4),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_items PRIMARY KEY (id),
    CONSTRAINT ck_items_reorder_level CHECK (reorder_level IS NULL OR reorder_level >= 0)
);

CREATE TABLE inv.warehouses (
    id uuid NOT NULL,
    code character varying(30) NOT NULL,
    name character varying(200) NOT NULL,
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_warehouses PRIMARY KEY (id)
);

CREATE TABLE inv.stock_balances (
    id uuid NOT NULL,
    item_id uuid NOT NULL,
    warehouse_id uuid NOT NULL,
    quantity numeric(19,4) NOT NULL,
    value numeric(19,4) NOT NULL,
    last_move_date date,
    CONSTRAINT pk_stock_balances PRIMARY KEY (id),
    CONSTRAINT ck_stock_balances_not_negative CHECK (quantity >= 0 AND value >= 0 AND (quantity > 0 OR value = 0)),
    CONSTRAINT fk_stock_balances_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE RESTRICT,
    CONSTRAINT fk_stock_balances_warehouses_warehouse_id FOREIGN KEY (warehouse_id) REFERENCES inv.warehouses (id) ON DELETE RESTRICT
);

CREATE TABLE inv.stock_documents (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    kind character varying(20) NOT NULL,
    date date NOT NULL,
    warehouse_id uuid NOT NULL,
    warehouse_code character varying(30) NOT NULL,
    to_warehouse_id uuid,
    to_warehouse_code character varying(30),
    contra_account_code character varying(20),
    reference character varying(50),
    notes character varying(500),
    total_value numeric(19,4),
    journal_id uuid,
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
    CONSTRAINT pk_stock_documents PRIMARY KEY (id),
    CONSTRAINT ck_stock_documents_contra CHECK ((kind IN ('Receipt', 'Issue')) = (contra_account_code IS NOT NULL)),
    CONSTRAINT ck_stock_documents_posted CHECK (posted_at IS NULL OR total_value IS NOT NULL),
    CONSTRAINT ck_stock_documents_transfer CHECK ((kind = 'Transfer') = (to_warehouse_id IS NOT NULL) AND (to_warehouse_id IS NULL OR to_warehouse_id <> warehouse_id)),
    CONSTRAINT fk_stock_documents_warehouses_to_warehouse_id FOREIGN KEY (to_warehouse_id) REFERENCES inv.warehouses (id) ON DELETE RESTRICT,
    CONSTRAINT fk_stock_documents_warehouses_warehouse_id FOREIGN KEY (warehouse_id) REFERENCES inv.warehouses (id) ON DELETE RESTRICT
);

CREATE TABLE inv.stock_document_lines (
    id uuid NOT NULL,
    document_id uuid NOT NULL,
    item_id uuid NOT NULL,
    item_code character varying(30) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_cost numeric(19,6),
    quantity_change numeric(19,4),
    value numeric(19,4),
    CONSTRAINT pk_stock_document_lines PRIMARY KEY (id),
    CONSTRAINT ck_stock_document_lines_amounts CHECK (quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0)),
    CONSTRAINT fk_stock_document_lines_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE RESTRICT,
    CONSTRAINT fk_stock_document_lines_stock_documents_document_id FOREIGN KEY (document_id) REFERENCES inv.stock_documents (id) ON DELETE CASCADE
);

CREATE TABLE inv.stock_moves (
    id uuid NOT NULL,
    document_id uuid NOT NULL,
    document_number character varying(20) NOT NULL,
    kind character varying(20) NOT NULL,
    date date NOT NULL,
    item_id uuid NOT NULL,
    warehouse_id uuid NOT NULL,
    quantity numeric(19,4) NOT NULL,
    value numeric(19,4) NOT NULL,
    quantity_after numeric(19,4) NOT NULL,
    value_after numeric(19,4) NOT NULL,
    CONSTRAINT pk_stock_moves PRIMARY KEY (id),
    CONSTRAINT ck_stock_moves_after CHECK (quantity <> 0 AND quantity_after >= 0 AND value_after >= 0),
    CONSTRAINT fk_stock_moves_items_item_id FOREIGN KEY (item_id) REFERENCES inv.items (id) ON DELETE RESTRICT,
    CONSTRAINT fk_stock_moves_stock_documents_document_id FOREIGN KEY (document_id) REFERENCES inv.stock_documents (id) ON DELETE RESTRICT,
    CONSTRAINT fk_stock_moves_warehouses_warehouse_id FOREIGN KEY (warehouse_id) REFERENCES inv.warehouses (id) ON DELETE RESTRICT
);

CREATE INDEX ix_audit_log_changed_at ON inv.audit_log (changed_at);

CREATE INDEX ix_audit_log_entity_type_entity_id ON inv.audit_log (entity_type, entity_id);

CREATE UNIQUE INDEX ix_items_code ON inv.items (code);

CREATE UNIQUE INDEX ix_stock_balances_item_id_warehouse_id ON inv.stock_balances (item_id, warehouse_id);

CREATE INDEX ix_stock_balances_warehouse_id ON inv.stock_balances (warehouse_id);

CREATE UNIQUE INDEX ix_stock_document_lines_document_id_item_id ON inv.stock_document_lines (document_id, item_id);

CREATE INDEX ix_stock_document_lines_item_id ON inv.stock_document_lines (item_id);

CREATE INDEX ix_stock_documents_kind_date ON inv.stock_documents (kind, date);

CREATE UNIQUE INDEX ix_stock_documents_number ON inv.stock_documents (number);

CREATE INDEX ix_stock_documents_to_warehouse_id ON inv.stock_documents (to_warehouse_id);

CREATE INDEX ix_stock_documents_warehouse_id ON inv.stock_documents (warehouse_id);

CREATE INDEX ix_stock_moves_document_id ON inv.stock_moves (document_id);

CREATE INDEX ix_stock_moves_item_id_warehouse_id_date ON inv.stock_moves (item_id, warehouse_id, date);

CREATE INDEX ix_stock_moves_warehouse_id ON inv.stock_moves (warehouse_id);

CREATE UNIQUE INDEX ix_warehouses_code ON inv.warehouses (code);
