-- AddPayables (ledger). Generated from the EF model on 2026-12-18; reviewed by: Claude (5 new tables, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.suppliers (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    currency_code character varying(3) NOT NULL,
    payable_account_code character varying(20) NOT NULL,
    payment_terms_days integer NOT NULL,
    tax_number character varying(30),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_suppliers PRIMARY KEY (id),
    CONSTRAINT ck_suppliers_terms CHECK (payment_terms_days BETWEEN 0 AND 365),
    CONSTRAINT fk_suppliers_currencies_currency_code FOREIGN KEY (currency_code) REFERENCES ledger.currencies (code) ON DELETE RESTRICT
);

CREATE TABLE ledger.ap_bills (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    supplier_invoice_number character varying(50) NOT NULL,
    supplier_id uuid NOT NULL,
    supplier_code character varying(20) NOT NULL,
    bill_date date NOT NULL,
    due_date date NOT NULL,
    currency_code character varying(3) NOT NULL,
    reference character varying(50),
    description character varying(200) NOT NULL,
    net_total numeric(19,4) NOT NULL,
    tax_total numeric(19,4) NOT NULL,
    gross_total numeric(19,4) NOT NULL,
    amount_paid numeric(19,4) NOT NULL,
    exchange_rate numeric(18,8),
    rate_date date,
    journal_id uuid,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_ap_bills PRIMARY KEY (id),
    CONSTRAINT ck_ap_bills_due CHECK (due_date >= bill_date),
    CONSTRAINT ck_ap_bills_paid CHECK (amount_paid >= 0 AND amount_paid <= gross_total),
    CONSTRAINT ck_ap_bills_totals CHECK (gross_total = net_total + tax_total AND gross_total > 0),
    CONSTRAINT fk_ap_bills_suppliers_supplier_id FOREIGN KEY (supplier_id) REFERENCES ledger.suppliers (id) ON DELETE RESTRICT
);

CREATE TABLE ledger.ap_payments (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    supplier_id uuid NOT NULL,
    supplier_code character varying(20) NOT NULL,
    payment_date date NOT NULL,
    currency_code character varying(3) NOT NULL,
    amount numeric(19,4) NOT NULL,
    bank_account_code character varying(20) NOT NULL,
    reference character varying(50),
    exchange_rate numeric(18,8),
    rate_date date,
    journal_id uuid,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_ap_payments PRIMARY KEY (id),
    CONSTRAINT ck_ap_payments_amount CHECK (amount > 0),
    CONSTRAINT fk_ap_payments_suppliers_supplier_id FOREIGN KEY (supplier_id) REFERENCES ledger.suppliers (id) ON DELETE RESTRICT
);

CREATE TABLE ledger.ap_bill_lines (
    id uuid NOT NULL,
    ap_bill_id uuid NOT NULL,
    line_no integer NOT NULL,
    description character varying(200) NOT NULL,
    expense_account_code character varying(20) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,4) NOT NULL,
    tax_code character varying(20),
    net numeric(19,4) NOT NULL,
    tax numeric(19,4) NOT NULL,
    CONSTRAINT pk_ap_bill_lines PRIMARY KEY (id),
    CONSTRAINT ck_ap_bill_lines_amounts CHECK (quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0),
    CONSTRAINT fk_ap_bill_lines_ap_bills_ap_bill_id FOREIGN KEY (ap_bill_id) REFERENCES ledger.ap_bills (id) ON DELETE CASCADE
);

CREATE TABLE ledger.ap_payment_allocations (
    id uuid NOT NULL,
    ap_payment_id uuid NOT NULL,
    ap_bill_id uuid NOT NULL,
    amount numeric(19,4) NOT NULL,
    CONSTRAINT pk_ap_payment_allocations PRIMARY KEY (id),
    CONSTRAINT ck_ap_payment_allocations_amount CHECK (amount > 0),
    CONSTRAINT fk_ap_payment_allocations_ap_bills_ap_bill_id FOREIGN KEY (ap_bill_id) REFERENCES ledger.ap_bills (id) ON DELETE RESTRICT,
    CONSTRAINT fk_ap_payment_allocations_ap_payments_ap_payment_id FOREIGN KEY (ap_payment_id) REFERENCES ledger.ap_payments (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX ix_ap_bill_lines_ap_bill_id_line_no ON ledger.ap_bill_lines (ap_bill_id, line_no);

CREATE UNIQUE INDEX ix_ap_bills_number ON ledger.ap_bills (number);

CREATE INDEX ix_ap_bills_supplier_id_bill_date ON ledger.ap_bills (supplier_id, bill_date);

CREATE UNIQUE INDEX ix_ap_bills_supplier_id_supplier_invoice_number ON ledger.ap_bills (supplier_id, supplier_invoice_number);

CREATE INDEX ix_ap_payment_allocations_ap_bill_id ON ledger.ap_payment_allocations (ap_bill_id);

CREATE UNIQUE INDEX ix_ap_payment_allocations_ap_payment_id_ap_bill_id ON ledger.ap_payment_allocations (ap_payment_id, ap_bill_id);

CREATE UNIQUE INDEX ix_ap_payments_number ON ledger.ap_payments (number);

CREATE INDEX ix_ap_payments_supplier_id_payment_date ON ledger.ap_payments (supplier_id, payment_date);

CREATE UNIQUE INDEX ix_suppliers_code ON ledger.suppliers (code);

CREATE INDEX ix_suppliers_currency_code ON ledger.suppliers (currency_code);
