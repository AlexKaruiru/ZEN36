-- AddStockSourceKey (inv). Generated from the EF model on 2026-12-19; reviewed by: Claude (nullable column + filtered unique index; no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE inv.stock_documents ADD source_key character varying(100);

CREATE UNIQUE INDEX ix_stock_documents_source_key ON inv.stock_documents (source_key) WHERE source_key IS NOT NULL;
