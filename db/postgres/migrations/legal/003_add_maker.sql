-- AddMaker (legal). Who entered what waits for approval, so nobody approves their own change after someone else
-- touched the record. Waiting records: whoever changed them last. Decided ones stay empty: the audit log has it.

ALTER TABLE legal.contracts ADD maker character varying(100);

UPDATE legal.contracts SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
