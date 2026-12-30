-- AddCreditException (sales). Generated from the EF model on 2026-12-30; reviewed by: Claude
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE sales.sales_orders ADD credit_exception character varying(300);
