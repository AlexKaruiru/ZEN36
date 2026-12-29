-- AddPayrollTaxes (hr). Generated from the EF model on 2026-12-29; reviewed by: Claude (only new empty columns; the check is widened)

ALTER TABLE hr.pay_item_rates DROP CONSTRAINT ck_pay_item_rates_values;

ALTER TABLE hr.pay_items ADD tax character varying(20);

ALTER TABLE hr.pay_item_rates ADD amount numeric(19,4);

ALTER TABLE hr.pay_item_rates ADD minimum numeric(19,4);

ALTER TABLE hr.employees ADD id_number character varying(20);

ALTER TABLE hr.employees ADD kra_pin character varying(11);

ALTER TABLE hr.employees ADD nssf_number character varying(20);

ALTER TABLE hr.employees ADD sha_number character varying(20);

ALTER TABLE hr.pay_item_rates ADD CONSTRAINT ck_pay_item_rates_values CHECK ((rate IS NULL OR rate BETWEEN 0 AND 100) AND (cap IS NULL OR cap >= 0) AND (relief IS NULL OR relief >= 0) AND (minimum IS NULL OR minimum >= 0) AND (amount IS NULL OR amount > 0));
