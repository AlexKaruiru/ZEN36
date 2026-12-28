-- Correcting a waiting record (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Until it is decided, whoever may enter a record may also correct it: all but its number, its lines replaced by new ones.
-- From the decision on, everything is fixed as before. The audit log keeps the lines that were replaced.

-- What another module made belongs to a record there: its source module never changes.

CREATE OR REPLACE FUNCTION ledger.fn_ar_invoice_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.source_module IS DISTINCT FROM OLD.source_module OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.customer_id <> OLD.customer_id OR NEW.invoice_date <> OLD.invoice_date OR NEW.due_date <> OLD.due_date
        OR NEW.currency_code <> OLD.currency_code OR NEW.net_total <> OLD.net_total OR NEW.tax_total <> OLD.tax_total)) THEN
        RAISE EXCEPTION 'Invoice % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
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

CREATE OR REPLACE FUNCTION ledger.fn_ar_receipt_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.customer_id <> OLD.customer_id OR NEW.receipt_date <> OLD.receipt_date OR NEW.amount <> OLD.amount
        OR NEW.currency_code <> OLD.currency_code OR NEW.bank_account_code <> OLD.bank_account_code)) THEN
        RAISE EXCEPTION 'Receipt % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.receipt_date <> OLD.receipt_date OR NEW.bank_account_code <> OLD.bank_account_code
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate OR NEW.status <> OLD.status) THEN
        RAISE EXCEPTION 'Receipt % is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE OR REPLACE FUNCTION ledger.fn_ap_bill_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.source_module IS DISTINCT FROM OLD.source_module OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.supplier_id <> OLD.supplier_id OR NEW.supplier_invoice_number <> OLD.supplier_invoice_number
        OR NEW.bill_date <> OLD.bill_date OR NEW.due_date <> OLD.due_date
        OR NEW.currency_code <> OLD.currency_code OR NEW.net_total <> OLD.net_total OR NEW.tax_total <> OLD.tax_total)) THEN
        RAISE EXCEPTION 'Bill % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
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

CREATE OR REPLACE FUNCTION ledger.fn_ap_payment_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.supplier_id <> OLD.supplier_id OR NEW.payment_date <> OLD.payment_date OR NEW.amount <> OLD.amount
        OR NEW.currency_code <> OLD.currency_code OR NEW.bank_account_code <> OLD.bank_account_code)) THEN
        RAISE EXCEPTION 'Payment % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id
        OR NEW.payment_date <> OLD.payment_date OR NEW.bank_account_code <> OLD.bank_account_code
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate OR NEW.status <> OLD.status) THEN
        RAISE EXCEPTION 'Payment % is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE OR REPLACE FUNCTION ledger.fn_bank_entry_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.bank_account_id <> OLD.bank_account_id OR NEW.kind <> OLD.kind OR NEW.entry_date <> OLD.entry_date
        OR NEW.amount <> OLD.amount OR NEW.counter_account_code <> OLD.counter_account_code)) THEN
        RAISE EXCEPTION 'Bank entry % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (NEW.journal_id IS DISTINCT FROM OLD.journal_id OR NEW.entry_date <> OLD.entry_date OR NEW.status <> OLD.status) THEN
        RAISE EXCEPTION 'Bank entry % is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE OR REPLACE FUNCTION ledger.fn_ar_invoice_lines_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM ledger.ar_invoices WHERE id = OLD.ar_invoice_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on ledger.ar_invoice_lines is not allowed: its document is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

DROP TRIGGER trg_ar_invoice_lines_no_change ON ledger.ar_invoice_lines;
CREATE TRIGGER trg_ar_invoice_lines_no_update BEFORE UPDATE ON ledger.ar_invoice_lines FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
CREATE TRIGGER trg_ar_invoice_lines_no_delete BEFORE DELETE ON ledger.ar_invoice_lines FOR EACH ROW EXECUTE FUNCTION ledger.fn_ar_invoice_lines_no_delete();

CREATE OR REPLACE FUNCTION ledger.fn_ar_receipt_allocations_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM ledger.ar_receipts WHERE id = OLD.ar_receipt_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on ledger.ar_receipt_allocations is not allowed: its document is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

DROP TRIGGER trg_ar_receipt_allocations_no_change ON ledger.ar_receipt_allocations;
CREATE TRIGGER trg_ar_receipt_allocations_no_update BEFORE UPDATE ON ledger.ar_receipt_allocations FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
CREATE TRIGGER trg_ar_receipt_allocations_no_delete BEFORE DELETE ON ledger.ar_receipt_allocations FOR EACH ROW EXECUTE FUNCTION ledger.fn_ar_receipt_allocations_no_delete();

CREATE OR REPLACE FUNCTION ledger.fn_ap_bill_lines_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM ledger.ap_bills WHERE id = OLD.ap_bill_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on ledger.ap_bill_lines is not allowed: its document is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

DROP TRIGGER trg_ap_bill_lines_no_change ON ledger.ap_bill_lines;
CREATE TRIGGER trg_ap_bill_lines_no_update BEFORE UPDATE ON ledger.ap_bill_lines FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
CREATE TRIGGER trg_ap_bill_lines_no_delete BEFORE DELETE ON ledger.ap_bill_lines FOR EACH ROW EXECUTE FUNCTION ledger.fn_ap_bill_lines_no_delete();

CREATE OR REPLACE FUNCTION ledger.fn_ap_payment_allocations_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM ledger.ap_payments WHERE id = OLD.ap_payment_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on ledger.ap_payment_allocations is not allowed: its document is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

DROP TRIGGER trg_ap_payment_allocations_no_change ON ledger.ap_payment_allocations;
CREATE TRIGGER trg_ap_payment_allocations_no_update BEFORE UPDATE ON ledger.ap_payment_allocations FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
CREATE TRIGGER trg_ap_payment_allocations_no_delete BEFORE DELETE ON ledger.ap_payment_allocations FOR EACH ROW EXECUTE FUNCTION ledger.fn_ap_payment_allocations_no_delete();
