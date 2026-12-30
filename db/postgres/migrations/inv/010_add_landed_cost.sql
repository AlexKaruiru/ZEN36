-- AddLandedCost (inv). Generated from the EF model on 2026-12-30; reviewed by: Claude (new nullable columns and wider checks; no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE inv.stock_moves DROP CONSTRAINT ck_stock_moves_after;

ALTER TABLE inv.stock_documents DROP CONSTRAINT ck_stock_documents_contra;

ALTER TABLE inv.stock_document_lines DROP CONSTRAINT ck_stock_document_lines_amounts;

ALTER TABLE inv.stock_documents ADD sold_account_code character varying(20);

ALTER TABLE inv.stock_document_lines ADD added_cost numeric(19,4);

ALTER TABLE inv.items ADD weight numeric(19,6);

ALTER TABLE inv.stock_moves ADD CONSTRAINT ck_stock_moves_after CHECK ((quantity <> 0) = (kind <> 'CostChange') AND quantity_after >= 0 AND value_after >= 0);

ALTER TABLE inv.stock_documents ADD CONSTRAINT ck_stock_documents_contra CHECK ((kind IN ('Receipt', 'Issue', 'CostChange')) = (contra_account_code IS NOT NULL));

ALTER TABLE inv.stock_document_lines ADD CONSTRAINT ck_stock_document_lines_amounts CHECK (quantity >= 0 AND (unit_cost IS NULL OR unit_cost >= 0) AND (value IS NULL OR value >= 0) AND (added_cost IS NULL OR added_cost >= 0));
