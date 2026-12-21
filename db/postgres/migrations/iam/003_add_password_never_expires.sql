-- AddPasswordNeverExpires (iam). Generated from the EF model on 2026-12-21; reviewed by: Claude (new column, DEFAULT FALSE covers existing rows)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE iam.user_credentials ADD password_never_expires boolean NOT NULL DEFAULT FALSE;
