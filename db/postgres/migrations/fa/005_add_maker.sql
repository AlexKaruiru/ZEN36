-- AddMaker (fa). Who entered what waits for approval, so nobody approves their own change after someone else
-- touched the record. Waiting records: whoever changed them last. Decided ones stay empty: the audit log has it.

ALTER TABLE fa.adjustments ADD maker character varying(100);
ALTER TABLE fa.assets ADD maker character varying(100);
ALTER TABLE fa.depreciation_runs ADD maker character varying(100);
ALTER TABLE fa.disposals ADD maker character varying(100);

UPDATE fa.adjustments SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE fa.assets SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE fa.depreciation_runs SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE fa.disposals SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
