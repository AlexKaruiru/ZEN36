-- AddJournalId (bnk). Generated from the EF model on 2026-12-24; reviewed by: Claude (one nullable column)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE bnk.gl_batches ADD journal_id uuid;
