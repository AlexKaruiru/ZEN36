-- AddMaker (proc). Who entered what waits for approval, so nobody approves their own change after someone else
-- touched the record. Waiting records: whoever changed them last. Decided ones stay empty: the audit log has it.

ALTER TABLE proc.goods_receipts ADD maker character varying(100);
ALTER TABLE proc.purchase_orders ADD maker character varying(100);

UPDATE proc.goods_receipts SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE proc.purchase_orders SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
