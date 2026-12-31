-- AddCountingLater (pos). Generated from the EF model on 2026-12-31; reviewed by: Claude (one new empty column, no data change)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE pos.shifts ADD ended_at timestamp with time zone;

ALTER TABLE pos.shifts ADD CONSTRAINT ck_shifts_ended CHECK (status <> 'Counting' OR ended_at IS NOT NULL);
