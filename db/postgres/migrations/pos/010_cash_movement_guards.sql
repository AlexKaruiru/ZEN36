-- Cash movement guards (pos). Hand-written; reviewed by: Claude (functions and triggers only, no data change).
-- A movement can only be voided, once, and stays on record. As pos/008, and: what went in and out is fixed once selling has ended.

CREATE OR REPLACE FUNCTION pos.fn_cash_movement_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.void_reason IS NOT NULL OR NEW.shift_id <> OLD.shift_id OR NEW.client_reference <> OLD.client_reference OR NEW.reason_code <> OLD.reason_code
        OR NEW.reason_name <> OLD.reason_name OR NEW.direction <> OLD.direction OR NEW.account_code <> OLD.account_code OR NEW.amount <> OLD.amount
        OR NEW.note IS DISTINCT FROM OLD.note THEN
        RAISE EXCEPTION 'A cash movement can only be voided, once' USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_cash_movements_rules BEFORE UPDATE ON pos.cash_movements FOR EACH ROW EXECUTE FUNCTION pos.fn_cash_movement_rules();
CREATE TRIGGER trg_cash_movements_no_delete BEFORE DELETE ON pos.cash_movements FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
CREATE TRIGGER trg_cash_reasons_no_delete BEFORE DELETE ON pos.cash_reasons FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();

CREATE OR REPLACE FUNCTION pos.fn_shift_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.till_id <> OLD.till_id OR NEW.opened_at <> OLD.opened_at OR NEW.opening_float <> OLD.opening_float THEN
        RAISE EXCEPTION 'Shift % number, till, opening time and float cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF (OLD.status <> 'Open' AND NEW.status = 'Open') OR (OLD.status <> 'Open' AND (NEW.ended_at IS DISTINCT FROM OLD.ended_at OR NEW.cash_in <> OLD.cash_in OR NEW.cash_out <> OLD.cash_out)) THEN
        RAISE EXCEPTION 'Selling has ended on shift %', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.status = 'Closed' AND (
        NEW.status <> OLD.status OR NEW.closed_at <> OLD.closed_at OR NEW.counted_cash <> OLD.counted_cash
        OR NEW.expected_cash <> OLD.expected_cash OR NEW.variance <> OLD.variance OR NEW.close_note IS DISTINCT FROM OLD.close_note
        OR (OLD.journal_number IS NOT NULL AND NEW.journal_number IS DISTINCT FROM OLD.journal_number)
        OR (OLD.stock_issue_number IS NOT NULL AND NEW.stock_issue_number IS DISTINCT FROM OLD.stock_issue_number)
        OR (OLD.posted AND NOT NEW.posted)) THEN
        RAISE EXCEPTION 'Shift % is closed: only its posting result can be recorded', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;
