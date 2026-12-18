-- Receivables guards (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) A customer's code, currency and receivable account never change (invoices were booked against them).
CREATE OR REPLACE FUNCTION ledger.fn_customer_terms_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.currency_code <> OLD.currency_code
       OR NEW.receivable_account_code <> OLD.receivable_account_code THEN
        RAISE EXCEPTION 'Customer % code, currency and receivable account cannot change', OLD.code
            USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_customers_terms_fixed
    BEFORE UPDATE ON ledger.customers
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_customer_terms_fixed();

-- 2) A posted invoice is frozen except amount_paid, which may only grow (receipts settle it).
CREATE OR REPLACE FUNCTION ledger.fn_ar_invoice_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.customer_id <> OLD.customer_id THEN
        RAISE EXCEPTION 'Invoice % number and customer cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.invoice_date <> OLD.invoice_date OR NEW.due_date <> OLD.due_date
        OR NEW.currency_code <> OLD.currency_code
        OR NEW.net_total <> OLD.net_total OR NEW.tax_total <> OLD.tax_total OR NEW.gross_total <> OLD.gross_total
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate OR NEW.rate_date IS DISTINCT FROM OLD.rate_date
        OR NEW.status <> OLD.status
        OR NEW.amount_paid < OLD.amount_paid) THEN
        RAISE EXCEPTION 'Invoice % is posted; only payments may be added', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_ar_invoices_posted_fixed
    BEFORE UPDATE ON ledger.ar_invoices
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_ar_invoice_posted_fixed();

-- 3) A posted receipt is frozen.
CREATE OR REPLACE FUNCTION ledger.fn_ar_receipt_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.customer_id <> OLD.customer_id OR NEW.amount <> OLD.amount
       OR NEW.currency_code <> OLD.currency_code THEN
        RAISE EXCEPTION 'Receipt % number, customer, amount and currency cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.receipt_date <> OLD.receipt_date OR NEW.bank_account_code <> OLD.bank_account_code
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate OR NEW.status <> OLD.status) THEN
        RAISE EXCEPTION 'Receipt % is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_ar_receipts_posted_fixed
    BEFORE UPDATE ON ledger.ar_receipts
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_ar_receipt_posted_fixed();

-- 4) Lines and allocations are written once; nothing in AR is ever deleted (reuses fn_block_change from 002).
CREATE TRIGGER trg_ar_invoice_lines_no_change
    BEFORE UPDATE OR DELETE ON ledger.ar_invoice_lines
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_ar_receipt_allocations_no_change
    BEFORE UPDATE OR DELETE ON ledger.ar_receipt_allocations
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_customers_no_delete
    BEFORE DELETE ON ledger.customers
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_ar_invoices_no_delete
    BEFORE DELETE ON ledger.ar_invoices
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_ar_receipts_no_delete
    BEFORE DELETE ON ledger.ar_receipts
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
