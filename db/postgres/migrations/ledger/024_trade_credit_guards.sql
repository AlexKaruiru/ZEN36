-- Trade credit guards (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) A note or refund: once decided nothing but its posting and the credit used changes; once posted only the credit used, which only grows.
CREATE OR REPLACE FUNCTION ledger.fn_trade_note_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.side <> OLD.side OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.party_code <> OLD.party_code OR NEW.customer_id IS DISTINCT FROM OLD.customer_id OR NEW.supplier_id IS DISTINCT FROM OLD.supplier_id
        OR NEW.ar_invoice_id IS DISTINCT FROM OLD.ar_invoice_id OR NEW.ap_bill_id IS DISTINCT FROM OLD.ap_bill_id
        OR NEW.date <> OLD.date OR NEW.currency_code <> OLD.currency_code OR NEW.net_total <> OLD.net_total OR NEW.tax_total <> OLD.tax_total)) THEN
        RAISE EXCEPTION 'Note % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.credit_used < OLD.credit_used OR (OLD.journal_id IS NOT NULL AND (
           NEW.journal_id IS DISTINCT FROM OLD.journal_id OR NEW.status <> OLD.status
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate OR NEW.rate_date IS DISTINCT FROM OLD.rate_date)) THEN
        RAISE EXCEPTION 'Note % is posted; only its credit may be used', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_trade_notes_posted_fixed BEFORE UPDATE ON ledger.trade_notes FOR EACH ROW EXECUTE FUNCTION ledger.fn_trade_note_posted_fixed();
CREATE TRIGGER trg_trade_notes_no_delete BEFORE DELETE ON ledger.trade_notes FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE OR REPLACE FUNCTION ledger.fn_trade_note_lines_no_delete() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM ledger.trade_notes WHERE id = OLD.trade_note_id AND status IN ('Pending', 'Returned')) THEN
        RAISE EXCEPTION 'DELETE on ledger.trade_note_lines is not allowed: its note is decided' USING ERRCODE = 'restrict_violation';
    END IF;
    RETURN OLD;
END $$;

CREATE TRIGGER trg_trade_note_lines_no_update BEFORE UPDATE ON ledger.trade_note_lines FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
CREATE TRIGGER trg_trade_note_lines_no_delete BEFORE DELETE ON ledger.trade_note_lines FOR EACH ROW EXECUTE FUNCTION ledger.fn_trade_note_lines_no_delete();

CREATE OR REPLACE FUNCTION ledger.fn_trade_refund_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.side <> OLD.side OR (OLD.status NOT IN ('Pending', 'Returned') AND (
           NEW.party_code <> OLD.party_code OR NEW.date <> OLD.date OR NEW.amount <> OLD.amount OR NEW.currency_code <> OLD.currency_code
        OR NEW.bank_account_code <> OLD.bank_account_code OR NEW.source_number <> OLD.source_number
        OR NEW.ar_receipt_id IS DISTINCT FROM OLD.ar_receipt_id OR NEW.ap_payment_id IS DISTINCT FROM OLD.ap_payment_id
        OR NEW.trade_note_id IS DISTINCT FROM OLD.trade_note_id)) THEN
        RAISE EXCEPTION 'Refund % number cannot change, nor anything else once it is decided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (NEW.journal_id IS DISTINCT FROM OLD.journal_id OR NEW.status <> OLD.status
        OR NEW.exchange_rate IS DISTINCT FROM OLD.exchange_rate) THEN
        RAISE EXCEPTION 'Refund % is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_trade_refunds_posted_fixed BEFORE UPDATE ON ledger.trade_refunds FOR EACH ROW EXECUTE FUNCTION ledger.fn_trade_refund_posted_fixed();
CREATE TRIGGER trg_trade_refunds_no_delete BEFORE DELETE ON ledger.trade_refunds FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

-- 2) Where a credit went is written once.
CREATE TRIGGER trg_credit_uses_no_change BEFORE UPDATE OR DELETE ON ledger.credit_uses FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

-- 3) What was credited on an invoice or bill, and used of a receipt or payment, only grows, and never beyond the amount.
CREATE OR REPLACE FUNCTION ledger.fn_amount_credited_grows() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.amount_credited < OLD.amount_credited THEN
        RAISE EXCEPTION '%: what was credited cannot be taken back', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_ar_invoices_credited BEFORE UPDATE ON ledger.ar_invoices FOR EACH ROW EXECUTE FUNCTION ledger.fn_amount_credited_grows();
CREATE TRIGGER trg_ap_bills_credited BEFORE UPDATE ON ledger.ap_bills FOR EACH ROW EXECUTE FUNCTION ledger.fn_amount_credited_grows();

CREATE OR REPLACE FUNCTION ledger.fn_credit_used_grows() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.credit_used < OLD.credit_used OR NEW.credit_used > NEW.amount THEN
        RAISE EXCEPTION '%: credit used cannot be taken back, nor be more than the amount', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_ar_receipts_credit_used BEFORE UPDATE ON ledger.ar_receipts FOR EACH ROW EXECUTE FUNCTION ledger.fn_credit_used_grows();
CREATE TRIGGER trg_ap_payments_credit_used BEFORE UPDATE ON ledger.ap_payments FOR EACH ROW EXECUTE FUNCTION ledger.fn_credit_used_grows();
