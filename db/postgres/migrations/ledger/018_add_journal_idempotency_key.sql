-- AddJournalIdempotencyKey (ledger). Generated from the EF model on 2026-12-18; reviewed by: Claude (1 nullable column + partial unique index, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE ledger.journal_entries ADD idempotency_key character varying(100);

CREATE UNIQUE INDEX ix_journal_entries_idempotency_key ON ledger.journal_entries (idempotency_key) WHERE idempotency_key IS NOT NULL;
