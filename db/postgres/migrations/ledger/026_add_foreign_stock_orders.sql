-- AddForeignStockOrders (ledger). Generated from the EF model on 2026-12-30; reviewed by: Claude (new columns empty or 0, checks widened, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE ledger.trade_note_lines DROP CONSTRAINT ck_trade_note_lines_amounts;

ALTER TABLE ledger.ap_bill_lines DROP CONSTRAINT ck_ap_bill_lines_amounts;

ALTER TABLE ledger.trade_note_lines ADD base_net numeric(19,4);

ALTER TABLE ledger.ap_bill_lines ADD base_net numeric(19,4);

ALTER TABLE ledger.trade_note_lines ADD CONSTRAINT ck_trade_note_lines_amounts CHECK (quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0 AND base_net >= 0);

ALTER TABLE ledger.ap_bill_lines ADD CONSTRAINT ck_ap_bill_lines_amounts CHECK (quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0 AND base_net >= 0);
