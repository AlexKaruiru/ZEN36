-- AddSourceModule (ledger). Generated from the EF model on 2026-12-28; reviewed by: Claude
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE ledger.ar_invoices ADD source_module character varying(20);

ALTER TABLE ledger.ap_bills ADD source_module character varying(20);

-- Waiting ones made before this was kept, by the reference their module gives them. Decided ones stay empty: they cannot be corrected anyway.
UPDATE ledger.ar_invoices SET source_module = CASE
        WHEN reference ~ '^SIV-[0-9]{6}$' THEN 'sales'
        WHEN reference LIKE 'FEES-%' THEN 'edu'
        WHEN reference LIKE 'HMS-%' THEN 'hms'
        WHEN reference LIKE 'PRJ-%' THEN 'prj' END
    WHERE status = 'Pending';
UPDATE ledger.ap_bills SET source_module = CASE
        WHEN reference ~ '^PI-[0-9]{6}$' THEN 'proc'
        WHEN reference ~ '^FEE-[0-9]{6}$' THEN 'legal' END
    WHERE status = 'Pending';
