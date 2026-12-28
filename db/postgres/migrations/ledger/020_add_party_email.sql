-- AddPartyEmail (ledger). Generated from the EF model on 2026-12-28; reviewed by: Claude (new empty columns only)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE ledger.suppliers ADD email character varying(200);

ALTER TABLE ledger.customers ADD email character varying(200);
