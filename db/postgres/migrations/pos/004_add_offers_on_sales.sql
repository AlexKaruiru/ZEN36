-- AddOffersOnSales (pos). Generated from the EF model on 2026-12-31; reviewed by: Claude (new columns empty or with a default, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE pos.sale_lines DROP CONSTRAINT ck_sale_lines_amounts;

ALTER TABLE pos.sale_lines ADD discount numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE pos.sale_lines ADD offer_code character varying(20);

ALTER TABLE pos.sale_lines ADD offer_name character varying(60);

ALTER TABLE pos.sale_lines ADD CONSTRAINT ck_sale_lines_amounts CHECK (quantity > 0 AND pack_size > 0 AND unit_price >= 0 AND net + tax = gross AND gross >= 0 AND discount >= 0 AND (discount = 0) = (offer_code IS NULL));
