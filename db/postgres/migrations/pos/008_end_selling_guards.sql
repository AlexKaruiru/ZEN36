-- Guards for shifts whose drawer is counted later (pos). Hand-written; reviewed by: Claude (function only, no data change).
-- As pos/002, and: once selling has ended it does not start again, and the moment it ended stays (the shift is booked on that day).

CREATE OR REPLACE FUNCTION pos.fn_shift_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.till_id <> OLD.till_id OR NEW.opened_at <> OLD.opened_at OR NEW.opening_float <> OLD.opening_float THEN
        RAISE EXCEPTION 'Shift % number, till, opening time and float cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF (OLD.status <> 'Open' AND NEW.status = 'Open') OR (OLD.status <> 'Open' AND NEW.ended_at IS DISTINCT FROM OLD.ended_at) THEN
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
