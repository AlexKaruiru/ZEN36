-- Cash and bank guards (ledger). Hand-written; reviewed by: Claude (triggers only, no data change).

-- 1) A bank account's code, currency and GL account never change (entries were posted against them).
CREATE OR REPLACE FUNCTION ledger.fn_bank_account_terms_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.code <> OLD.code OR NEW.currency_code <> OLD.currency_code OR NEW.gl_account_code <> OLD.gl_account_code THEN
        RAISE EXCEPTION 'Bank account % code, currency and GL account cannot change', OLD.code USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_bank_accounts_terms_fixed
    BEFORE UPDATE ON ledger.bank_accounts
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_bank_account_terms_fixed();

-- 2) A posted bank entry is frozen.
CREATE OR REPLACE FUNCTION ledger.fn_bank_entry_posted_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.bank_account_id <> OLD.bank_account_id OR NEW.kind <> OLD.kind
       OR NEW.amount <> OLD.amount OR NEW.counter_account_code <> OLD.counter_account_code THEN
        RAISE EXCEPTION 'Bank entry % number, account, kind, amount and counter account cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.journal_id IS NOT NULL AND (NEW.journal_id IS DISTINCT FROM OLD.journal_id OR NEW.entry_date <> OLD.entry_date OR NEW.status <> OLD.status) THEN
        RAISE EXCEPTION 'Bank entry % is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_bank_entries_posted_fixed
    BEFORE UPDATE ON ledger.bank_entries
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_bank_entry_posted_fixed();

-- 3) Statement lines: content never changes (only the match); a matched line can't be deleted.
CREATE OR REPLACE FUNCTION ledger.fn_bank_statement_line_guard() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF OLD.matched_journal_line_id IS NOT NULL THEN
            RAISE EXCEPTION 'Statement line % is matched; unmatch it before deleting', OLD.id USING ERRCODE = 'check_violation';
        END IF;
        RETURN OLD;
    END IF;
    IF NEW.bank_account_id <> OLD.bank_account_id OR NEW.line_date <> OLD.line_date OR NEW.amount <> OLD.amount THEN
        RAISE EXCEPTION 'Statement line % account, date and amount cannot change', OLD.id USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_bank_statement_lines_guard
    BEFORE UPDATE OR DELETE ON ledger.bank_statement_lines
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_bank_statement_line_guard();

-- 4) Bank accounts and entries are never deleted (reuses fn_block_change from 002_guards.sql).
CREATE TRIGGER trg_bank_accounts_no_delete
    BEFORE DELETE ON ledger.bank_accounts
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();

CREATE TRIGGER trg_bank_entries_no_delete
    BEFORE DELETE ON ledger.bank_entries
    FOR EACH ROW EXECUTE FUNCTION ledger.fn_block_change();
