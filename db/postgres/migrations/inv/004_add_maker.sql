-- AddMaker (inv). Who entered what waits for approval, so nobody approves their own change after someone else
-- touched the record. Waiting records: whoever changed them last. Decided ones stay empty: the audit log has it.

ALTER TABLE inv.stock_documents ADD maker character varying(100);

UPDATE inv.stock_documents SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
