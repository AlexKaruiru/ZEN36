-- AddGoodsOnTheWay (inv). Generated from the EF model on 2026-12-31; reviewed by: Claude (new columns have a default; the replaced checks only add conditions)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE inv.stock_document_lines DROP CONSTRAINT ck_stock_document_lines_amounts;

ALTER TABLE inv.stock_document_line_batches DROP CONSTRAINT ck_stock_document_line_batches_quantity;

ALTER TABLE inv.warehouses ADD is_transit boolean NOT NULL DEFAULT FALSE;

ALTER TABLE inv.stock_documents ADD transit_warehouse_id uuid;

ALTER TABLE inv.stock_document_lines ADD missing numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE inv.stock_document_line_batches ADD missing numeric(19,4) NOT NULL DEFAULT 0.0;

CREATE UNIQUE INDEX ix_warehouses_is_transit ON inv.warehouses (is_transit) WHERE is_transit;

CREATE INDEX ix_stock_documents_transit_warehouse_id ON inv.stock_documents (transit_warehouse_id) WHERE transit_warehouse_id IS NOT NULL;

ALTER TABLE inv.stock_documents ADD CONSTRAINT ck_stock_documents_transit CHECK ((transit_warehouse_id IS NULL OR kind IN ('Transfer', 'Arrival')) AND (kind <> 'Arrival' OR (transit_warehouse_id IS NOT NULL AND reverses_id IS NOT NULL)));

ALTER TABLE inv.stock_document_lines ADD CONSTRAINT ck_stock_document_lines_amounts CHECK (quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0) AND (added_cost IS NULL OR added_cost >= 0) AND missing >= 0);

ALTER TABLE inv.stock_document_line_batches ADD CONSTRAINT ck_stock_document_line_batches_quantity CHECK (quantity >= 0 AND missing >= 0);

ALTER TABLE inv.stock_documents ADD CONSTRAINT fk_stock_documents_warehouses_transit_warehouse_id FOREIGN KEY (transit_warehouse_id) REFERENCES inv.warehouses (id) ON DELETE RESTRICT;
