-- Held sales guards (pos). Hand-written; reviewed by: Claude (triggers only, no data change).
-- A held sale leaves the list once, and stays on record with who took it off: taking the cash and discarding the basket is a known trick.

CREATE OR REPLACE FUNCTION pos.fn_held_sale_rules() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.status <> 'Held' OR NEW.shift_id <> OLD.shift_id OR NEW.till_code <> OLD.till_code OR NEW.warehouse_code <> OLD.warehouse_code
        OR NEW.client_reference <> OLD.client_reference OR NEW.note IS DISTINCT FROM OLD.note THEN
        RAISE EXCEPTION 'A held sale can only be recalled or discarded, once' USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_held_sales_rules BEFORE UPDATE ON pos.held_sales FOR EACH ROW EXECUTE FUNCTION pos.fn_held_sale_rules();
CREATE TRIGGER trg_held_sales_no_delete BEFORE DELETE ON pos.held_sales FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
CREATE TRIGGER trg_held_sale_lines_frozen BEFORE UPDATE OR DELETE ON pos.held_sale_lines FOR EACH ROW EXECUTE FUNCTION pos.fn_block_change();
