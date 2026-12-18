-- AddReceivables (ledger). Generated from the EF model on 2026-12-18; reviewed by: Claude (6 new tables, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

CREATE TABLE ledger.customers (
    id uuid NOT NULL,
    code character varying(20) NOT NULL,
    name character varying(200) NOT NULL,
    currency_code character varying(3) NOT NULL,
    receivable_account_code character varying(20) NOT NULL,
    payment_terms_days integer NOT NULL,
    credit_limit numeric(19,4),
    tax_number character varying(30),
    is_active boolean NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_customers PRIMARY KEY (id),
    CONSTRAINT ck_customers_terms CHECK (payment_terms_days BETWEEN 0 AND 365 AND (credit_limit IS NULL OR credit_limit >= 0)),
    CONSTRAINT fk_customers_currencies_currency_code FOREIGN KEY (currency_code) REFERENCES ledger.currencies (code) ON DELETE RESTRICT
);

CREATE TABLE ledger.document_counters (
    series character varying(30) NOT NULL,
    last_number bigint NOT NULL,
    CONSTRAINT pk_document_counters PRIMARY KEY (series)
);

CREATE TABLE ledger.ar_invoices (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    customer_id uuid NOT NULL,
    customer_code character varying(20) NOT NULL,
    invoice_date date NOT NULL,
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
    CONSTRAINT pk_ar_invoices PRIMARY KEY (id),
    CONSTRAINT ck_ar_invoices_due CHECK (due_date >= invoice_date),
    CONSTRAINT ck_ar_invoices_paid CHECK (amount_paid >= 0 AND amount_paid <= gross_total),
    CONSTRAINT ck_ar_invoices_totals CHECK (gross_total = net_total + tax_total AND gross_total > 0),
    CONSTRAINT fk_ar_invoices_customers_customer_id FOREIGN KEY (customer_id) REFERENCES ledger.customers (id) ON DELETE RESTRICT
);

CREATE TABLE ledger.ar_receipts (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    customer_id uuid NOT NULL,
    customer_code character varying(20) NOT NULL,
    receipt_date date NOT NULL,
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
    CONSTRAINT pk_ar_receipts PRIMARY KEY (id),
    CONSTRAINT ck_ar_receipts_amount CHECK (amount > 0),
    CONSTRAINT fk_ar_receipts_customers_customer_id FOREIGN KEY (customer_id) REFERENCES ledger.customers (id) ON DELETE RESTRICT
);

CREATE TABLE ledger.ar_invoice_lines (
    id uuid NOT NULL,
    ar_invoice_id uuid NOT NULL,
    line_no integer NOT NULL,
    description character varying(200) NOT NULL,
    income_account_code character varying(20) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,4) NOT NULL,
    tax_code character varying(20),
    net numeric(19,4) NOT NULL,
    tax numeric(19,4) NOT NULL,
    CONSTRAINT pk_ar_invoice_lines PRIMARY KEY (id),
    CONSTRAINT ck_ar_invoice_lines_amounts CHECK (quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0),
    CONSTRAINT fk_ar_invoice_lines_ar_invoices_ar_invoice_id FOREIGN KEY (ar_invoice_id) REFERENCES ledger.ar_invoices (id) ON DELETE CASCADE
);

CREATE TABLE ledger.ar_receipt_allocations (
    id uuid NOT NULL,
    ar_receipt_id uuid NOT NULL,
    ar_invoice_id uuid NOT NULL,
    amount numeric(19,4) NOT NULL,
    CONSTRAINT pk_ar_receipt_allocations PRIMARY KEY (id),
    CONSTRAINT ck_ar_receipt_allocations_amount CHECK (amount > 0),
    CONSTRAINT fk_ar_receipt_allocations_ar_invoices_ar_invoice_id FOREIGN KEY (ar_invoice_id) REFERENCES ledger.ar_invoices (id) ON DELETE RESTRICT,
    CONSTRAINT fk_ar_receipt_allocations_ar_receipts_ar_receipt_id FOREIGN KEY (ar_receipt_id) REFERENCES ledger.ar_receipts (id) ON DELETE CASCADE
);

CREATE UNIQUE INDEX ix_ar_invoice_lines_ar_invoice_id_line_no ON ledger.ar_invoice_lines (ar_invoice_id, line_no);

CREATE INDEX ix_ar_invoices_customer_id_invoice_date ON ledger.ar_invoices (customer_id, invoice_date);

CREATE UNIQUE INDEX ix_ar_invoices_number ON ledger.ar_invoices (number);

CREATE INDEX ix_ar_receipt_allocations_ar_invoice_id ON ledger.ar_receipt_allocations (ar_invoice_id);

CREATE UNIQUE INDEX ix_ar_receipt_allocations_ar_receipt_id_ar_invoice_id ON ledger.ar_receipt_allocations (ar_receipt_id, ar_invoice_id);

CREATE INDEX ix_ar_receipts_customer_id_receipt_date ON ledger.ar_receipts (customer_id, receipt_date);

CREATE UNIQUE INDEX ix_ar_receipts_number ON ledger.ar_receipts (number);

CREATE UNIQUE INDEX ix_customers_code ON ledger.customers (code);

CREATE INDEX ix_customers_currency_code ON ledger.customers (currency_code);
