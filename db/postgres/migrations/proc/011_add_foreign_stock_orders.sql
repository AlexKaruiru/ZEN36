-- AddForeignStockOrders (proc). Generated from the EF model on 2026-12-30; reviewed by: Claude (new columns empty or 0, checks widened, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE proc.purchase_order_lines DROP CONSTRAINT ck_purchase_order_lines_quantities;

ALTER TABLE proc.purchase_order_lines ADD unbilled_value numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE proc.goods_receipts ADD exchange_rate numeric(18,8);

ALTER TABLE proc.goods_receipts ADD rate_date date;

ALTER TABLE proc.purchase_order_lines ADD CONSTRAINT ck_purchase_order_lines_quantities CHECK (quantity > 0 AND unit_price >= 0 AND received >= 0 AND received <= quantity AND invoiced >= 0 AND returned >= 0 AND invoiced + returned <= received AND unbilled_value >= 0);
