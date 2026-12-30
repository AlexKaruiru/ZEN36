-- Landed cost guards (proc). Hand-written; reviewed by: Claude (triggers only, no data change).
-- Entered once: only its approval and its posting change, and nothing after that. Its receipts, costs and shares never change.
CREATE OR REPLACE FUNCTION proc.fn_landed_cost_fixed() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.posted_at IS NOT NULL THEN
        RAISE EXCEPTION '% is posted and cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    IF NEW.number <> OLD.number OR NEW.date <> OLD.date OR NEW.warehouse_code <> OLD.warehouse_code OR NEW.total <> OLD.total THEN
        RAISE EXCEPTION 'What % adds cannot change', OLD.number USING ERRCODE = 'check_violation';
    END IF;
    RETURN NEW;
END $$;

CREATE TRIGGER trg_landed_costs_fixed BEFORE UPDATE ON proc.landed_costs FOR EACH ROW EXECUTE FUNCTION proc.fn_landed_cost_fixed();
CREATE TRIGGER trg_landed_costs_no_delete BEFORE DELETE ON proc.landed_costs FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_landed_cost_receipts_frozen BEFORE UPDATE OR DELETE ON proc.landed_cost_receipts FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_landed_cost_lines_frozen BEFORE UPDATE OR DELETE ON proc.landed_cost_lines FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
CREATE TRIGGER trg_landed_cost_items_frozen BEFORE UPDATE OR DELETE ON proc.landed_cost_items FOR EACH ROW EXECUTE FUNCTION proc.fn_block_change();
