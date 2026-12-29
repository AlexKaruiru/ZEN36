-- AddTradeNoteSource (ledger). Generated from the EF model on 2026-12-28; reviewed by: Claude (new columns, both empty for notes entered here)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE ledger.trade_notes ADD reference character varying(50);

ALTER TABLE ledger.trade_notes ADD source_module character varying(20);

CREATE UNIQUE INDEX ix_trade_notes_source_module_reference ON ledger.trade_notes (source_module, reference) WHERE source_module IS NOT NULL;
