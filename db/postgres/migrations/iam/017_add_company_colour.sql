-- AddCompanyColour (iam). Generated from the EF model on 2026-12-30; reviewed by: Claude (one new column that may be empty)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE iam.company_details ADD colour character varying(20);
