-- AddMaker (sales). Who entered what waits for approval, so nobody approves their own change after someone else
-- touched the record. Waiting records: whoever changed them last. Decided ones stay empty: the audit log has it.

ALTER TABLE sales.deliveries ADD maker character varying(100);
ALTER TABLE sales.sales_orders ADD maker character varying(100);

UPDATE sales.deliveries SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE sales.sales_orders SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
