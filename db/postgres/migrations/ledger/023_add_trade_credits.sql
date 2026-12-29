-- AddTradeCredits (ledger). Generated from the EF model on 2026-12-28; reviewed by: Claude (4 new tables, 4 new columns with a default, no drops)
-- Check: renames (EF writes drop + add = data loss), NOT NULL columns on existing rows (need a DEFAULT or a backfill).

ALTER TABLE ledger.ar_receipts ADD credit_used numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE ledger.ar_invoices ADD amount_credited numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE ledger.ap_payments ADD credit_used numeric(19,4) NOT NULL DEFAULT 0.0;

ALTER TABLE ledger.ap_bills ADD amount_credited numeric(19,4) NOT NULL DEFAULT 0.0;

CREATE TABLE ledger.trade_notes (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    customer_id uuid,
    supplier_id uuid,
    party_code character varying(20) NOT NULL,
    date date NOT NULL,
    ar_invoice_id uuid,
    ap_bill_id uuid,
    document_number character varying(20),
    party_number character varying(50),
    currency_code character varying(3) NOT NULL,
    description character varying(200) NOT NULL,
    net_total numeric(19,4) NOT NULL,
    tax_total numeric(19,4) NOT NULL,
    gross_total numeric(19,4) NOT NULL,
    credit_used numeric(19,4) NOT NULL,
    exchange_rate numeric(18,8),
    rate_date date,
    journal_id uuid,
    side character varying(10) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    maker character varying(100),
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_trade_notes PRIMARY KEY (id),
    CONSTRAINT ck_trade_notes_side CHECK ((side = 'Receivable' AND customer_id IS NOT NULL AND supplier_id IS NULL AND ap_bill_id IS NULL) OR (side = 'Payable' AND supplier_id IS NOT NULL AND customer_id IS NULL AND ar_invoice_id IS NULL)),
    CONSTRAINT ck_trade_notes_totals CHECK (gross_total = net_total + tax_total AND gross_total > 0),
    CONSTRAINT ck_trade_notes_used CHECK (credit_used >= 0 AND credit_used <= gross_total),
    CONSTRAINT fk_trade_notes_ap_bills_ap_bill_id FOREIGN KEY (ap_bill_id) REFERENCES ledger.ap_bills (id) ON DELETE RESTRICT,
    CONSTRAINT fk_trade_notes_ar_invoices_ar_invoice_id FOREIGN KEY (ar_invoice_id) REFERENCES ledger.ar_invoices (id) ON DELETE RESTRICT,
    CONSTRAINT fk_trade_notes_customers_customer_id FOREIGN KEY (customer_id) REFERENCES ledger.customers (id) ON DELETE RESTRICT,
    CONSTRAINT fk_trade_notes_suppliers_supplier_id FOREIGN KEY (supplier_id) REFERENCES ledger.suppliers (id) ON DELETE RESTRICT
);

CREATE TABLE ledger.trade_note_lines (
    id uuid NOT NULL,
    trade_note_id uuid NOT NULL,
    line_no integer NOT NULL,
    description character varying(200) NOT NULL,
    account_code character varying(20) NOT NULL,
    quantity numeric(19,4) NOT NULL,
    unit_price numeric(19,4) NOT NULL,
    tax_code character varying(20),
    net numeric(19,4) NOT NULL,
    tax numeric(19,4) NOT NULL,
    CONSTRAINT pk_trade_note_lines PRIMARY KEY (id),
    CONSTRAINT ck_trade_note_lines_amounts CHECK (quantity > 0 AND unit_price >= 0 AND net >= 0 AND tax >= 0),
    CONSTRAINT fk_trade_note_lines_trade_notes_trade_note_id FOREIGN KEY (trade_note_id) REFERENCES ledger.trade_notes (id) ON DELETE CASCADE
);

CREATE TABLE ledger.trade_refunds (
    id uuid NOT NULL,
    number character varying(20) NOT NULL,
    party_code character varying(20) NOT NULL,
    date date NOT NULL,
    currency_code character varying(3) NOT NULL,
    amount numeric(19,4) NOT NULL,
    bank_account_code character varying(20) NOT NULL,
    reference character varying(50),
    ar_receipt_id uuid,
    ap_payment_id uuid,
    trade_note_id uuid,
    source_number character varying(20) NOT NULL,
    exchange_rate numeric(18,8),
    rate_date date,
    journal_id uuid,
    side character varying(10) NOT NULL,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    is_deleted boolean NOT NULL,
    deleted_by character varying(100),
    deleted_at timestamp with time zone,
    status character varying(20) NOT NULL,
    maker character varying(100),
    verified_by character varying(100),
    verified_at timestamp with time zone,
    verifier_remarks character varying(500),
    CONSTRAINT pk_trade_refunds PRIMARY KEY (id),
    CONSTRAINT ck_trade_refunds_amount CHECK (amount > 0),
    CONSTRAINT ck_trade_refunds_source CHECK (num_nonnulls(ar_receipt_id, ap_payment_id, trade_note_id) = 1),
    CONSTRAINT fk_trade_refunds_ap_payments_ap_payment_id FOREIGN KEY (ap_payment_id) REFERENCES ledger.ap_payments (id) ON DELETE RESTRICT,
    CONSTRAINT fk_trade_refunds_ar_receipts_ar_receipt_id FOREIGN KEY (ar_receipt_id) REFERENCES ledger.ar_receipts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_trade_refunds_trade_notes_trade_note_id FOREIGN KEY (trade_note_id) REFERENCES ledger.trade_notes (id) ON DELETE RESTRICT
);

CREATE TABLE ledger.credit_uses (
    id uuid NOT NULL,
    side character varying(10) NOT NULL,
    party_code character varying(20) NOT NULL,
    date date NOT NULL,
    currency_code character varying(3) NOT NULL,
    amount numeric(19,4) NOT NULL,
    ar_receipt_id uuid,
    ap_payment_id uuid,
    trade_note_id uuid,
    source_number character varying(20) NOT NULL,
    ar_invoice_id uuid,
    ap_bill_id uuid,
    trade_refund_id uuid,
    target_number character varying(20) NOT NULL,
    journal_id uuid,
    created_by character varying(100) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    modified_by character varying(100),
    modified_at timestamp with time zone,
    CONSTRAINT pk_credit_uses PRIMARY KEY (id),
    CONSTRAINT ck_credit_uses_amount CHECK (amount > 0),
    CONSTRAINT ck_credit_uses_source CHECK (num_nonnulls(ar_receipt_id, ap_payment_id, trade_note_id) = 1),
    CONSTRAINT ck_credit_uses_target CHECK (num_nonnulls(ar_invoice_id, ap_bill_id, trade_refund_id) = 1),
    CONSTRAINT fk_credit_uses_ap_bills_ap_bill_id FOREIGN KEY (ap_bill_id) REFERENCES ledger.ap_bills (id) ON DELETE RESTRICT,
    CONSTRAINT fk_credit_uses_ap_payments_ap_payment_id FOREIGN KEY (ap_payment_id) REFERENCES ledger.ap_payments (id) ON DELETE RESTRICT,
    CONSTRAINT fk_credit_uses_ar_invoices_ar_invoice_id FOREIGN KEY (ar_invoice_id) REFERENCES ledger.ar_invoices (id) ON DELETE RESTRICT,
    CONSTRAINT fk_credit_uses_ar_receipts_ar_receipt_id FOREIGN KEY (ar_receipt_id) REFERENCES ledger.ar_receipts (id) ON DELETE RESTRICT,
    CONSTRAINT fk_credit_uses_trade_notes_trade_note_id FOREIGN KEY (trade_note_id) REFERENCES ledger.trade_notes (id) ON DELETE RESTRICT,
    CONSTRAINT fk_credit_uses_trade_refunds_trade_refund_id FOREIGN KEY (trade_refund_id) REFERENCES ledger.trade_refunds (id) ON DELETE RESTRICT
);

ALTER TABLE ledger.ar_invoices ADD CONSTRAINT ck_ar_invoices_credited CHECK (amount_credited >= 0 AND amount_credited <= gross_total);

ALTER TABLE ledger.ap_bills ADD CONSTRAINT ck_ap_bills_credited CHECK (amount_credited >= 0 AND amount_credited <= gross_total);

CREATE INDEX ix_credit_uses_ap_bill_id ON ledger.credit_uses (ap_bill_id);

CREATE INDEX ix_credit_uses_ap_payment_id ON ledger.credit_uses (ap_payment_id);

CREATE INDEX ix_credit_uses_ar_invoice_id ON ledger.credit_uses (ar_invoice_id);

CREATE INDEX ix_credit_uses_ar_receipt_id ON ledger.credit_uses (ar_receipt_id);

CREATE INDEX ix_credit_uses_party_code ON ledger.credit_uses (party_code);

CREATE INDEX ix_credit_uses_trade_note_id ON ledger.credit_uses (trade_note_id);

CREATE INDEX ix_credit_uses_trade_refund_id ON ledger.credit_uses (trade_refund_id);

CREATE UNIQUE INDEX ix_trade_note_lines_trade_note_id_line_no ON ledger.trade_note_lines (trade_note_id, line_no);

CREATE INDEX ix_trade_notes_ap_bill_id ON ledger.trade_notes (ap_bill_id);

CREATE INDEX ix_trade_notes_ar_invoice_id ON ledger.trade_notes (ar_invoice_id);

CREATE INDEX ix_trade_notes_customer_id ON ledger.trade_notes (customer_id);

CREATE UNIQUE INDEX ix_trade_notes_number ON ledger.trade_notes (number);

CREATE INDEX ix_trade_notes_party_code ON ledger.trade_notes (party_code);

CREATE INDEX ix_trade_notes_supplier_id ON ledger.trade_notes (supplier_id);

CREATE INDEX ix_trade_refunds_ap_payment_id ON ledger.trade_refunds (ap_payment_id);

CREATE INDEX ix_trade_refunds_ar_receipt_id ON ledger.trade_refunds (ar_receipt_id);

CREATE UNIQUE INDEX ix_trade_refunds_number ON ledger.trade_refunds (number);

CREATE INDEX ix_trade_refunds_party_code ON ledger.trade_refunds (party_code);

CREATE INDEX ix_trade_refunds_trade_note_id ON ledger.trade_refunds (trade_note_id);
