-- AddPacksAndListPrice (pos). Generated from the EF model on 2026-12-30; reviewed by: Claude (new columns empty or with a default, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE pos.sale_lines DROP CONSTRAINT ck_sale_lines_amounts;

ALTER TABLE pos.sale_lines ALTER COLUMN item_code TYPE character varying(30);

ALTER TABLE pos.sale_lines ADD list_price numeric(19,4);

ALTER TABLE pos.sale_lines ADD pack character varying(20);

ALTER TABLE pos.sale_lines ADD pack_size numeric(19,4) NOT NULL DEFAULT 1.0;

ALTER TABLE pos.sale_lines ADD CONSTRAINT ck_sale_lines_amounts CHECK (quantity > 0 AND pack_size > 0 AND unit_price >= 0 AND net + tax = gross);
