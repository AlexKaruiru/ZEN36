-- POS guards (pos). Hand-written; reviewed by: Claude (triggers only, no data change).
-- The pos schema has its own copy of the block function: modules never depend on another module's schema.

CREATE OR REPLACE FUNCTION pos.fn_block_change() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION '% on pos.% is not allowed: till records are kept for audit', TG_OP, TG_TABLE_NAME
        USING ERRCODE = 'restrict_violation';
END $$;

-- 1) A shift keeps its number, till, opening time and float. Once closed, the cash-up figures are fixed:
--    only the posting result (journal, stock issue, posted, error) may still be recorded.
CREATE OR REPLACE FUNCTION pos.fn_shift_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.till_id <> OLD.till_id OR NEW.opened_at <> OLD.opened_at OR NEW.opening_float <> OLD.opening_float THEN
        RAISE EXCEPTION 'Shift % number, till, opening time and float cannot change', OLD.number USING ERRCODE = 'check_violation';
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

CREATE TRIGGER trg_shifts_rules BEFORE UPDATE ON pos.shifts FOR EACH ROW EXECUTE FUNCTION pos.fn_shift_rules();

-- 2) A sale only ever changes from Completed to Voided, and only while its shift is open.
CREATE OR REPLACE FUNCTION pos.fn_sale_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.number <> OLD.number OR NEW.shift_id <> OLD.shift_id OR NEW.client_reference <> OLD.client_reference OR NEW.sold_at <> OLD.sold_at
        OR NEW.total <> OLD.total OR NEW.change <> OLD.change OR NEW.customer_name IS DISTINCT FROM OLD.customer_name THEN
        RAISE EXCEPTION 'Sale % cannot be edited; void it instead', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.status <> OLD.status AND NOT (OLD.status = 'Completed' AND NEW.status = 'Voided'
        AND EXISTS (SELECT 1 FROM pos.shifts s WHERE s.id = OLD.shift_id AND s.status = 'Open')) THEN
        RAISE EXCEPTION 'Sale % can only be voided while its shift is open', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF OLD.status = 'Voided' AND NEW.void_reason IS DISTINCT FROM OLD.void_reason THEN
        RAISE EXCEPTION 'Sale % is voided', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_sales_rules BEFORE UPDATE ON pos.sales FOR EACH ROW EXECUTE FUNCTION pos.fn_sale_rules();

-- 3) Nothing is deleted; sale lines and payments never change.
CREATE TRIGGER trg_payment_methods_no_delete BEFORE DELETE ON pos.payment_methods FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
CREATE TRIGGER trg_tills_no_delete BEFORE DELETE ON pos.tills FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
CREATE TRIGGER trg_shifts_no_delete BEFORE DELETE ON pos.shifts FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
CREATE TRIGGER trg_sales_no_delete BEFORE DELETE ON pos.sales FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
CREATE TRIGGER trg_sale_lines_frozen BEFORE UPDATE OR DELETE ON pos.sale_lines FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
CREATE TRIGGER trg_sale_payments_frozen BEFORE UPDATE OR DELETE ON pos.sale_payments FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
