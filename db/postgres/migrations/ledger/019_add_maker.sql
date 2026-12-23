-- AddMaker (ledger). Who entered what waits for approval, so nobody approves their own change after someone else
-- touched the record. Waiting records: whoever changed them last. Decided ones stay empty: the audit log has it.

ALTER TABLE ledger.ap_bills ADD maker character varying(100);
ALTER TABLE ledger.ap_payments ADD maker character varying(100);
ALTER TABLE ledger.ar_invoices ADD maker character varying(100);
ALTER TABLE ledger.ar_receipts ADD maker character varying(100);
ALTER TABLE ledger.bank_entries ADD maker character varying(100);
ALTER TABLE ledger.budgets ADD maker character varying(100);
ALTER TABLE ledger.exchange_rates ADD maker character varying(100);
ALTER TABLE ledger.posting_rules ADD maker character varying(100);
ALTER TABLE ledger.tax_codes ADD maker character varying(100);

UPDATE ledger.ap_bills SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.ap_payments SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.ar_invoices SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.ar_receipts SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.bank_entries SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.budgets SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.exchange_rates SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.posting_rules SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
UPDATE ledger.tax_codes SET maker = COALESCE(modified_by, created_by) WHERE status = 'Pending';
