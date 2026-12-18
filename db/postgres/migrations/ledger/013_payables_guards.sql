-- Payables guards (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) A supplier's code, currency and payable account never change (bills were booked against them).
CREATE OR REPLACE FUNCTION ledger.fn_supplier_terms_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.currency_code <> OLD.currency_code
       OR NEW.payable_account_code <> OLD.payable_account_code THEN
        RAISE EXCEPTION 'Supplier % code, currency and payable account cannot change', OLD.code
            USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_suppliers_terms_fixed
    BEFORE UPDATE ON ledger.suppliers
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_supplier_terms_fixed();

-- 2) A posted bill is frozen except amount_paid, which may only grow (payments settle it).
CREATE OR REPLACE FUNCTION ledger.fn_ap_bill_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.supplier_id <> OLD.supplier_id OR NEW.supplier_invoice_number <> OLD.supplier_invoice_number THEN
        RAISE EXCEPTION 'Bill % number, supplier and supplier invoice number cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.bill_date <> OLD.bill_date OR NEW.due_date <> OLD.due_date
        OR NEW.currency_code <> OLD.currency_code
        OR NEW.net_total <> OLD.net_total OR NEW.tax_total <> OLD.tax_total OR NEW.gross_total <> OLD.gross_total
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate OR NEW.rate_date IS DISTINCT FROM OLD.rate_date
        OR NEW.status <> OLD.status
        OR NEW.amount_paid < OLD.amount_paid) THEN
        RAISE EXCEPTION 'Bill % is posted; only payments may be added', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_ap_bills_posted_fixed
    BEFORE UPDATE ON ledger.ap_bills
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_ap_bill_posted_fixed();

-- 3) A posted payment is frozen.
CREATE OR REPLACE FUNCTION ledger.fn_ap_payment_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.supplier_id <> OLD.supplier_id OR NEW.amount <> OLD.amount
       OR NEW.currency_code <> OLD.currency_code THEN
        RAISE EXCEPTION 'Payment % number, supplier, amount and currency cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.payment_date <> OLD.payment_date OR NEW.bank_account_code <> OLD.bank_account_code
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate OR NEW.status <> OLD.status) THEN
        RAISE EXCEPTION 'Payment % is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_ap_payments_posted_fixed
    BEFORE UPDATE ON ledger.ap_payments
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_ap_payment_posted_fixed();

-- 4) Lines and allocations are written once; nothing in AP is ever deleted (reuses fn_block_change from 002).
CREATE TRIGGER trg_ap_bill_lines_no_change
    BEFORE UPDATE OR DELETE ON ledger.ap_bill_lines
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_ap_payment_allocations_no_change
    BEFORE UPDATE OR DELETE ON ledger.ap_payment_allocations
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_suppliers_no_delete
    BEFORE DELETE ON ledger.suppliers
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_ap_bills_no_delete
    BEFORE DELETE ON ledger.ap_bills
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_ap_payments_no_delete
    BEFORE DELETE ON ledger.ap_payments
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
